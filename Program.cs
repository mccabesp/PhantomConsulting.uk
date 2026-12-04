using System.Net;
using System.Net.Http.Json;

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