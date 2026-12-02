using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using DnsClient;

var builder = WebApplication.CreateBuilder(args);

DotNetEnv.Env.NoClobber().Load(Path.Combine(builder.Environment.ContentRootPath, ".env"));
builder.Configuration.AddEnvironmentVariables();
builder.Configuration.AddCommandLine(args);

// MVC renders the site on the server; no client-side framework is required.
builder.Services.AddControllersWithViews();
builder.Services.AddHostedService<DnsSyncService>();
builder.Services.AddSingleton<HttpsCertificateSelector>();
builder.WebHost.ConfigureKestrel(options =>
{
    options.ConfigureHttpsDefaults(https =>
    {
        var certificates = options.ApplicationServices.GetRequiredService<HttpsCertificateSelector>();
        https.ServerCertificateSelector = (_, hostname) => certificates.Select(hostname);
    });
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    // Re-execute failed requests through MVC without exposing exception details to visitors.
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

// Attribute routes handle the named pages; the conventional route also resolves the home page.
app.UseStaticFiles();
app.UseRouting();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// DNS synchronization service.
public class DnsSyncService : BackgroundService
{
    private readonly ILogger<DnsSyncService> _logger;
    private readonly string SourceDomain;
    private readonly string TargetDomain;
    private readonly string GoDaddyApiUrl;
    private readonly int _maxSyncIntervalSeconds;
    private readonly HttpClient _httpClient;
    private readonly ILookupClient _dnsClient;
    private int _syncIntervalSeconds;

    public DnsSyncService(ILogger<DnsSyncService> logger, IConfiguration configuration)
    {
        _logger = logger;
        SourceDomain = GetRequiredSetting(configuration, "DnsSync:SourceDomain");
        TargetDomain = GetRequiredSetting(configuration, "DnsSync:TargetDomain");
        GoDaddyApiUrl = GetRequiredSetting(configuration, "DnsSync:GoDaddyApiUrl");
        var apiKey = GetRequiredSetting(configuration, "DnsSync:GoDaddyApiKey");
        var apiSecret = GetRequiredSetting(configuration, "DnsSync:GoDaddyApiSecret");
        if (!int.TryParse(configuration["DnsSync:MaxSyncIntervalSeconds"], out _maxSyncIntervalSeconds) || _maxSyncIntervalSeconds <= 0)
        {
            throw new InvalidOperationException("DnsSync:MaxSyncIntervalSeconds must be a positive integer.");
        }

        _syncIntervalSeconds = _maxSyncIntervalSeconds;
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"sso-key {apiKey}:{apiSecret}");
        _dnsClient = new LookupClient();
    }

    private static string GetRequiredSetting(IConfiguration configuration, string key) =>
        !string.IsNullOrWhiteSpace(configuration[key])
            ? configuration[key]!
            : throw new InvalidOperationException($"Missing required configuration: {key}.");

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("DNS Sync Service started");

        // Run once immediately on startup
        await SyncDnsRecordsAsync(stoppingToken);

        // Then run periodically based on TTL
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(_syncIntervalSeconds), stoppingToken);
            await SyncDnsRecordsAsync(stoppingToken);
        }
    }

    private async Task SyncDnsRecordsAsync(CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Starting DNS record synchronization...");

            // Step 1 & 2: Lookup DNS records with accurate TTL using DnsClient.NET
            var sourceRecord = await LookupDnsRecordAsync(SourceDomain);
            if (sourceRecord == null)
            {
                _logger.LogWarning($"Failed to lookup DNS record for {SourceDomain}");
                return;
            }

            _logger.LogInformation($"Source domain {SourceDomain}: IP={sourceRecord.IpAddress}, TTL={sourceRecord.Ttl}s");

            var targetRecord = await LookupDnsRecordAsync(TargetDomain);
            if (targetRecord == null)
            {
                _logger.LogWarning($"Failed to lookup DNS record for {TargetDomain}");
            }
            else
            {
                _logger.LogInformation($"Target domain {TargetDomain}: IP={targetRecord.IpAddress}, TTL={targetRecord.Ttl}s");
            }

            //If IP of target domain is identical to source domain then no need to update GoDaddy record
            if (targetRecord != null && targetRecord.IpAddress == sourceRecord.IpAddress)
            {
                _logger.LogInformation("Target domain IP matches source domain IP. No update needed.");
                return;
            }

            // Step 3: Get record from GoDaddy API
            var godaddyRecord = await GetGoDaddyDnsRecordAsync(TargetDomain, cancellationToken);
            if (godaddyRecord == null)
            {
                _logger.LogWarning("Failed to retrieve DNS record from GoDaddy API");
                return;
            }

            _logger.LogInformation($"GoDaddy API record for {TargetDomain}: IP={godaddyRecord.IpAddress}, TTL={godaddyRecord.Ttl}s");

            // Update sync interval based on the source domain TTL.
            int newInterval = Math.Min(sourceRecord.Ttl, _maxSyncIntervalSeconds);
            if (newInterval != _syncIntervalSeconds)
            {
                _syncIntervalSeconds = newInterval;
                _logger.LogInformation($"Updated sync interval to {_syncIntervalSeconds} seconds ({_syncIntervalSeconds / 60} minutes)");
            }

            // Step 4: Compare and update if different
            if (sourceRecord.IpAddress != godaddyRecord.IpAddress)
            {
                _logger.LogWarning($"IP mismatch detected. Updating {TargetDomain} from {godaddyRecord.IpAddress} to {sourceRecord.IpAddress}");
                bool updateSuccess = await UpdateGoDaddyDnsRecordAsync(TargetDomain, sourceRecord.IpAddress, sourceRecord.Ttl, cancellationToken);
                if (updateSuccess)
                {
                    _logger.LogInformation($"Successfully updated {TargetDomain} A record to {sourceRecord.IpAddress}");
                }
                else
                {
                    _logger.LogError($"Failed to update {TargetDomain} A record");
                }
            }
            else
            {
                _logger.LogInformation("DNS records are in sync");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error during DNS sync: {ex.Message}");
        }
    }

    private async Task<DnsRecord?> LookupDnsRecordAsync(string domain)
    {
        try
        {
            var result = await _dnsClient.QueryAsync(domain, QueryType.A);
            
            var aRecords = result.Answers.ARecords().ToList();
            if (aRecords.Count == 0)
            {
                _logger.LogWarning($"No A records found for {domain}");
                return null;
            }

            var firstRecord = aRecords[0];
            return new DnsRecord
            {
                IpAddress = firstRecord.Address.ToString(),
                Ttl = (int)firstRecord.TimeToLive
            };
        }
        catch (Exception ex)
        {
            _logger.LogError($"DNS lookup failed for {domain}: {ex.Message}");
            return null;
        }
    }

    private async Task<DnsRecord?> GetGoDaddyDnsRecordAsync(string domain, CancellationToken cancellationToken)
    {
        try
        {
            var url = $"{GoDaddyApiUrl}/domains/{domain}/records/A/@";
            var response = await _httpClient.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError($"GoDaddy API error: {response.StatusCode}");
                return null;
            }

            var records = await response.Content.ReadFromJsonAsync<List<GoDaddyARecord>>(cancellationToken: cancellationToken);
            if (records == null || records.Count == 0)
            {
                return null;
            }

            var firstRecord = records[0];
            return new DnsRecord
            {
                IpAddress = firstRecord.Data,
                Ttl = firstRecord.Ttl
            };
        }
        catch (Exception ex)
        {
            _logger.LogError($"GoDaddy API lookup failed: {ex.Message}");
            return null;
        }
    }

    private async Task<bool> UpdateGoDaddyDnsRecordAsync(string domain, string ipAddress, int ttl, CancellationToken cancellationToken)
    {
        try
        {
            var url = $"{GoDaddyApiUrl}/domains/{domain}/records/A/@";
            var updateData = new List<GoDaddyARecord>
            {
                new GoDaddyARecord
                {
                    Data = ipAddress,
                    Ttl = ttl
                }
            };

            var content = JsonContent.Create(updateData);
            var response = await _httpClient.PutAsync(url, content, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError($"GoDaddy API update failed: {response.StatusCode} - {await response.Content.ReadAsStringAsync(cancellationToken)}");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError($"Failed to update GoDaddy DNS record: {ex.Message}");
            return false;
        }
    }
}

public class DnsRecord
{
    public string IpAddress { get; set; } = string.Empty;
    public int Ttl { get; set; }
}

public class GoDaddyARecord
{
    [JsonPropertyName("data")]
    public string Data { get; set; } = string.Empty;

    [JsonPropertyName("ttl")]
    public int Ttl { get; set; }
}
