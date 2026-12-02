using System.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Azure;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using Microsoft.AspNetCore.Server.Kestrel.Https;

public sealed class HttpsCertificateSelector : IDisposable
{
    private readonly IConfiguration configuration;
    private readonly IWebHostEnvironment environment;
    private readonly ILogger<HttpsCertificateSelector> logger;
    private readonly Func<string, StoreLocation, bool, X509Certificate2?> _loadStoreCertificate;
    private readonly Func<X509Certificate2?> _loadKeyVaultCertificate;
    private readonly object _lock = new();
    private X509Certificate2? _publicCertificate;
    private X509Certificate2? _localhostCertificate;

    public HttpsCertificateSelector(
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ILogger<HttpsCertificateSelector> logger)
    {
        this.configuration = configuration;
        this.environment = environment;
        this.logger = logger;
        _loadStoreCertificate = LoadStoreCertificate;
        _loadKeyVaultCertificate = LoadKeyVaultCertificate;
    }

    internal HttpsCertificateSelector(
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ILogger<HttpsCertificateSelector> logger,
        Func<string, StoreLocation, bool, X509Certificate2?> loadStoreCertificate,
        Func<X509Certificate2?>? loadKeyVaultCertificate = null)
        : this(configuration, environment, logger)
    {
        _loadStoreCertificate = loadStoreCertificate;
        _loadKeyVaultCertificate = loadKeyVaultCertificate ?? LoadKeyVaultCertificate;
    }

    public X509Certificate2 Select(string? hostname)
    {
        lock (_lock)
        {
            if (string.Equals(hostname, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                _localhostCertificate ??= _loadStoreCertificate("localhost", StoreLocation.CurrentUser, true);
                if (_localhostCertificate != null)
                {
                    return _localhostCertificate;
                }

                logger.LogWarning("No localhost certificate is available; using the public certificate, which may not match localhost.");
            }

            return _publicCertificate ??= LoadPublicCertificate();
        }
    }

    private X509Certificate2 LoadPublicCertificate()
    {
        var certificate = _loadStoreCertificate("phantomconsulting.uk", StoreLocation.LocalMachine, false)
            ?? _loadKeyVaultCertificate()
            ?? LoadPfxCertificate();

        if (certificate == null)
        {
            logger.LogError("No HTTPS certificate could be loaded from the certificate store, Azure Key Vault, or the PFX file.");
            throw new InvalidOperationException("No HTTPS certificate could be loaded from the certificate store, Azure Key Vault, or the PFX file.");
        }

        return certificate;
    }

    private X509Certificate2? LoadStoreCertificate(string subject, StoreLocation location, bool allowInvalid)
    {
        try
        {
            var certificate = CertificateLoader.LoadFromStoreCert(subject, "My", location, allowInvalid);
            if (certificate != null && certificate.HasPrivateKey)
            {
                logger.LogInformation("Loaded HTTPS certificate for {Subject} from {Location}\\My.", subject, location);
                return certificate;
            }

            certificate?.Dispose();
            logger.LogWarning("No usable HTTPS certificate for {Subject} was found in {Location}\\My.", subject, location);
        }
        catch (Exception ex) when (ex is CryptographicException or SecurityException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Unable to load HTTPS certificate for {Subject} from {Location}\\My.", subject, location);
        }

        return null;
    }

    private X509Certificate2? LoadKeyVaultCertificate()
    {
        var vaultUrl = configuration["HttpsCertificate:KeyVault:Url"];
        var secretName = configuration["HttpsCertificate:KeyVault:SecretName"];
        if (string.IsNullOrWhiteSpace(vaultUrl) || string.IsNullOrWhiteSpace(secretName))
        {
            logger.LogWarning("Azure Key Vault HTTPS certificate settings are not configured.");
            return null;
        }

        if (!Uri.TryCreate(vaultUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            logger.LogWarning("HttpsCertificate:KeyVault:Url must be an absolute HTTPS URL.");
            return null;
        }

        try
        {
            var client = new SecretClient(uri, new DefaultAzureCredential());
            var secret = client.GetSecret(secretName).Value;
            var data = Convert.FromBase64String(secret.Value);
            // Windows Schannel cannot use ephemeral private keys for TLS.
            var certificate = X509CertificateLoader.LoadPkcs12(data, null, X509KeyStorageFlags.DefaultKeySet);
            return ValidateCertificate(certificate, "Azure Key Vault");
        }
        catch (Exception ex) when (ex is RequestFailedException or AuthenticationFailedException or
                                   FormatException or CryptographicException or ArgumentException or
                                   HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Unable to load the HTTPS certificate from Azure Key Vault.");
            return null;
        }
    }

    private X509Certificate2? LoadPfxCertificate()
    {
        var password = configuration["HttpsCertificate:Pfx:Password"];
        if (string.IsNullOrEmpty(password))
        {
            logger.LogWarning("HttpsCertificate:Pfx:Password is not configured.");
            return null;
        }

        var path = Path.Combine(environment.ContentRootPath, "PhantomConsulting.uk.pfx");
        try
        {
            var certificate = X509CertificateLoader.LoadPkcs12FromFile(path, password, X509KeyStorageFlags.DefaultKeySet);
            return ValidateCertificate(certificate, "PFX file");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            logger.LogWarning(ex, "Unable to load the HTTPS certificate from {Path}.", path);
            return null;
        }
    }

    private X509Certificate2? ValidateCertificate(X509Certificate2 certificate, string source)
    {
        var now = DateTime.UtcNow;
        var serverAuth = certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>()
            .All(extension => extension.EnhancedKeyUsages.Cast<Oid>().Any(oid => oid.Value == "1.3.6.1.5.5.7.3.1"));
        if (!certificate.HasPrivateKey || certificate.NotBefore.ToUniversalTime() > now ||
            certificate.NotAfter.ToUniversalTime() < now || !serverAuth)
        {
            certificate.Dispose();
            logger.LogWarning("The HTTPS certificate from {Source} is missing a private key, is outside its validity period, or cannot be used for server authentication.", source);
            return null;
        }

        logger.LogInformation("Loaded HTTPS certificate from {Source}.", source);
        return certificate;
    }

    public void Dispose()
    {
        _localhostCertificate?.Dispose();
        _publicCertificate?.Dispose();
    }
}
