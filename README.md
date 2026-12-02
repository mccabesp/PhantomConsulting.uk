# Phantom Consulting website

An ASP.NET Core MVC website for Phantom Consulting Ltd. Pages are rendered on the server and use local CSS and original SVG illustrations; there are no JavaScript libraries or external image dependencies. The site's content is static, but it requires an ASP.NET Core host rather than a static-file-only host.

## Run locally

Install the .NET 10 SDK, configure the DNS sync credentials as described below, then from this folder run:

```powershell
dotnet run
```

Kestrel listens on all available IPv4 and IPv6 interfaces on HTTP port 80 and HTTPS port 443. Open `http://localhost` or `https://localhost`, or use an accessible address of the host from another device. Both HTTP and HTTPS are served directly; HTTP is not redirected to HTTPS. Ensure those ports are free and the application has permission to bind them; remote access also depends on the host firewall and network configuration. Listening on all interfaces exposes the site to reachable networks.

HTTPS uses separate certificates selected by hostname. The public certificate must have a private key and cover both `phantomconsulting.uk` and `*.phantomconsulting.uk`. A wildcard covers one subdomain level, such as `www.phantomconsulting.uk`; DNS records are also required for each hostname.

The public certificate is loaded on the first HTTPS connection, in this order:

1. A valid certificate with subject `phantomconsulting.uk` in the Windows `LocalMachine\My` store.
2. The backing secret of an Azure Key Vault certificate, configured with `HttpsCertificate__KeyVault__Url` and `HttpsCertificate__KeyVault__SecretName`. The secret must contain an exportable, base64-encoded PFX with its private key. The hosting identity needs permission to read the secret; `DefaultAzureCredential` uses the configured Azure identity or managed identity.
3. `PhantomConsulting.uk.pfx` in the application's content root, using `HttpsCertificate__Pfx__Password`.

Set these optional settings in the hosting environment or the ignored `.env` file, not in source control. Provision the PFX separately when publishing and restrict access to the hosting account. Certificate loading failures are logged and the next source is tried. If no source succeeds, the HTTPS handshake fails and HTTP remains available; subsequent HTTPS connections retry. A certificate that loads successfully but is rejected by the TLS provider during the handshake does not trigger a fallback. Certificates are cached after successful loading, so restart the application after renewal.

For local development, create and trust a localhost certificate with `dotnet dev-certs https --trust`. The localhost certificate is loaded from the hosting account's `CurrentUser\My` store and must also be trusted by each local client. If it is unavailable, the public certificate is used instead, but clients will reject it for `localhost` unless it also covers that name. The SYSTEM startup task therefore needs its own accessible localhost certificate; this setup has not been configured or verified. Neither certificate is normally valid for connections by IP address.

The public certificate must be renewed before it expires. Posh-ACME does not automatically schedule renewal or deploy renewed certificates: configure a renewal task that can access its GoDaddy credentials, deploy each renewed certificate to the chosen source, and restart the website to load it. Keep certificate private keys and credentials out of source control.

Publish with `dotnet publish -c Release` and run the published application on an ASP.NET Core-compatible host. A reverse proxy or other process cannot occupy the same host ports as Kestrel.

## Configure DNS synchronization

`appsettings.json` contains the DNS source and target domains, GoDaddy API URL, and maximum synchronization interval in seconds. The service checks immediately on startup. When it retrieves a GoDaddy record, it adjusts the subsequent interval to the source record's TTL, capped by the configured maximum.

Copy `.env.example` to `.env` in the application's content root and set `DnsSync__GoDaddyApiKey` and `DnsSync__GoDaddyApiSecret` to your GoDaddy credentials. The application loads this file on startup; existing environment variables take precedence, as do command-line configuration arguments. Alternatively, supply both credentials through the hosting environment without a `.env` file. Missing credentials or invalid interval settings cause startup to fail.

The `.env` file is ignored by Git and is not included in published output; provision it separately in the deployed application's content root, restrict access to the hosting account, and never commit it. The credentials previously present in source code should be revoked and replaced.

## Configure the contact page

The contact address is deliberately blank because no public business email address was supplied. Until configured, the form explains that it is unavailable and its button is disabled. Set `Contact:Email` to a public business email in configuration, for example in `appsettings.json`:

```json
"Contact": {
  "Email": "your-public-business-address@example.com"
}
```

Alternatively, set the `Contact__Email` environment variable in the hosting environment. Replace the example with the actual address; it is not a working destination.

After validation the site displays a link that opens a draft in the visitor's email application. The visitor must review and send it themselves; the site does not send or store enquiries. An email application must be configured on the visitor's device. Consider an appropriate privacy notice and a server-side or third-party delivery service if the business later needs direct submissions. The form has length limits, but mail clients may impose additional limits on draft links.

Before publishing, review all text, add verified company/contact and legal details as appropriate, and set a genuine contact address. The site does not invent an office address, phone number or registration number.

## Source map

- `Program.cs` configures MVC, static files and routes.
- `HttpsCertificateSelector.cs` selects and caches HTTPS certificates; `Tests/` contains certificate selection and TLS tests.
- `PhantomConsulting.csproj` targets .NET 10.
- `appsettings.json` contains logging, host, DNS sync and contact settings; `appsettings.Development.json` contains development logging overrides.
- `Controllers/` contains the service catalogue and page actions; see its README.
- `Models/` contains service and contact view models; see its README.
- `Views/` contains Razor templates, shared layout and page views; see its README.
- `wwwroot/` contains locally served CSS and images; see its README.
- `Properties/` contains local launch settings; see its README.
- `.gitignore` excludes generated build output and local Visual Studio files.

`bin/` and `obj/` are generated by the .NET build and are not source folders.
