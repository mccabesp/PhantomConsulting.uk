using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class HttpsCertificateSelectorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"phantom-cert-test-{Guid.NewGuid():N}");

    public HttpsCertificateSelectorTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void StoreCertificateTakesPrecedenceOverKeyVaultAndPfx()
    {
        var stored = CreateCertificate();
        using var selector = CreateSelector((subject, location, allowInvalid) =>
        {
            Assert.Equal("phantomconsulting.uk", subject);
            Assert.Equal(StoreLocation.LocalMachine, location);
            Assert.False(allowInvalid);
            return stored;
        }, () => throw new InvalidOperationException("Key Vault must not be called."));

        Assert.Same(stored, selector.Select("phantomconsulting.uk"));
    }

    [Fact]
    public void KeyVaultCertificateTakesPrecedenceOverPfx()
    {
        var vaultCertificate = CreateCertificate();
        using var selector = CreateSelector((_, _, _) => null, () => vaultCertificate);
        Assert.Same(vaultCertificate, selector.Select("phantomconsulting.uk"));
    }

    [Fact]
    public void FallsBackToPasswordProtectedPfxAndCachesIt()
    {
        using var certificate = CreateCertificate();
        WritePfx(certificate, "password");
        using var selector = CreateSelector((_, _, _) => null, () => null, "password");
        var loaded = selector.Select("phantomconsulting.uk");
        Assert.Equal(certificate.Thumbprint, loaded.Thumbprint);
        File.Delete(Path.Combine(_root, "PhantomConsulting.uk.pfx"));
        Assert.Same(loaded, selector.Select("www.phantomconsulting.uk"));
    }

    [Fact]
    public void InvalidKeyVaultConfigurationFallsBackToPfx()
    {
        using var certificate = CreateCertificate();
        WritePfx(certificate, "password");
        using var selector = CreateSelector((_, _, _) => null, password: "password",
            vaultUrl: "invalid-url", secretName: "certificate");
        Assert.Equal(certificate.Thumbprint, selector.Select("phantomconsulting.uk").Thumbprint);
    }

    [Fact]
    public void MissingOrWrongPfxPasswordFailsAndLaterRequestsRetry()
    {
        using var certificate = CreateCertificate();
        WritePfx(certificate, "correct");
        using var selector = CreateSelector((_, _, _) => null, () => null, "wrong");
        Assert.Throws<InvalidOperationException>(() => selector.Select("phantomconsulting.uk"));
        WritePfx(certificate, "wrong");
        Assert.Equal(certificate.Thumbprint, selector.Select("phantomconsulting.uk").Thumbprint);
    }

    [Fact]
    public void LocalhostUsesItsOwnStoreCertificate()
    {
        var local = CreateCertificate();
        using var selector = CreateSelector((subject, location, allowInvalid) =>
        {
            Assert.Equal("localhost", subject);
            Assert.Equal(StoreLocation.CurrentUser, location);
            Assert.True(allowInvalid);
            return local;
        }, () => throw new InvalidOperationException("Key Vault must not be called."));
        Assert.Same(local, selector.Select("LOCALHOST"));
    }

    [Fact]
    public void MissingLocalhostCertificateUsesPublicFallback()
    {
        var publicCertificate = CreateCertificate();
        using var selector = CreateSelector((_, _, _) => null, () => publicCertificate);
        Assert.Same(publicCertificate, selector.Select("localhost"));
    }

    [Fact]
    public void PfxWithoutPrivateKeyIsRejected()
    {
        using var certificate = CreateCertificate();
        using var publicOnly = X509CertificateLoader.LoadCertificate(certificate.Export(X509ContentType.Cert));
        WritePfx(publicOnly, "password");
        using var selector = CreateSelector((_, _, _) => null, () => null, "password");
        Assert.Throws<InvalidOperationException>(() => selector.Select("phantomconsulting.uk"));
    }

    [Fact]
    public async Task HttpRemainsAvailableAndTlsRetriesAfterCertificateAppears()
    {
        using var certificate = CreateCertificate();
        using var selector = CreateSelector((_, _, _) => null, () => null, "password");
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = _root });
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, 0);
            options.Listen(IPAddress.Loopback, 0, listen =>
                listen.UseHttps(https => https.ServerCertificateSelector = (_, hostname) => selector.Select(hostname)));
        });
        await using var app = builder.Build();
        app.MapGet("/", () => "OK");
        await app.StartAsync();
        try
        {
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
            var http = new Uri(addresses.Single(address => address.StartsWith("http://")));
            var https = new Uri(addresses.Single(address => address.StartsWith("https://")));
            using var client = new HttpClient();
            Assert.Equal("OK", await client.GetStringAsync(http));
            await Assert.ThrowsAnyAsync<Exception>(() => ConnectTls(https.Port));
            Assert.Equal("OK", await client.GetStringAsync(http));
            WritePfx(certificate, "password");
            Assert.Equal(certificate.Thumbprint, await ConnectTls(https.Port));
        }
        finally
        {
            await app.StopAsync();
        }
    }

    private static async Task<string> ConnectTls(int port)
    {
        using var socket = new TcpClient();
        await socket.ConnectAsync(IPAddress.Loopback, port);
        using var tls = new SslStream(socket.GetStream(), false, (_, _, _, _) => true);
        await tls.AuthenticateAsClientAsync("phantomconsulting.uk");
        return tls.RemoteCertificate!.GetCertHashString();
    }

    private HttpsCertificateSelector CreateSelector(
        Func<string, StoreLocation, bool, X509Certificate2?> store,
        Func<X509Certificate2?>? vault = null,
        string? password = null,
        string? vaultUrl = null,
        string? secretName = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HttpsCertificate:Pfx:Password"] = password,
            ["HttpsCertificate:KeyVault:Url"] = vaultUrl,
            ["HttpsCertificate:KeyVault:SecretName"] = secretName
        }).Build();
        var environment = new TestEnvironment { ContentRootPath = _root };
        return new HttpsCertificateSelector(configuration, environment, NullLogger<HttpsCertificateSelector>.Instance, store, vault);
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=phantomconsulting.uk", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private void WritePfx(X509Certificate2 certificate, string password) =>
        File.WriteAllBytes(Path.Combine(_root, "PhantomConsulting.uk.pfx"), certificate.Export(X509ContentType.Pfx, password));

    public void Dispose()
    {
        var path = Path.Combine(_root, "PhantomConsulting.uk.pfx");
        if (File.Exists(path)) File.Delete(path);
        Directory.Delete(_root);
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
