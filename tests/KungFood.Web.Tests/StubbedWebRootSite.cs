using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Hosting;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace KungFood.Web.Tests;

/// <summary>The API host with a stand-in for the web app's build output as its web root.</summary>
internal sealed class StubbedWebRootSite(
    string environment = "Development",
    bool storedKeys = false,
    string dataProtectionKeySecret = StubbedWebRootSite.DataProtectionKeySecret
) : WebApplicationFactory<Program>
{
    public const string IndexHtml =
        "<!doctype html><html><body><div id=\"app\"></div></body></html>";
    public const string ServerDomain = "kitchen.test";
    public const string Origin = "https://kitchen.test";
    public const string KeySecret = "a secret of the web tests that is long enough";
    public const string DataProtectionKeySecret =
        "a data protection secret of the web tests, long enough";

    // The tests have no database to keep the key in.
    private static readonly string SigningKey = Convert.ToBase64String(
        System.Security.Cryptography.RSA.Create(2048).ExportPkcs8PrivateKey()
    );

    private readonly string _webRoot = BuildWebRoot();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseWebRoot(_webRoot);
        builder.UseSetting("ConnectionStrings:kungfood", "Host=localhost;Database=unused");
        builder.UseSetting("Passkeys:ServerDomain", ServerDomain);
        builder.UseSetting("Passkeys:Origins:0", Origin);
        builder.UseSetting("OAuth:KeySecret", KeySecret);
        builder.UseSetting("DataProtection:KeySecret", dataProtectionKeySecret);
        builder.UseSetting("OAuth:SigningKey", SigningKey);
        builder.ConfigureServices(services =>
        {
            services.Configure<HealthCheckServiceOptions>(options => options.Registrations.Clear());
            services.DisableAllWolverineMessagePersistence();
            // The tests have no bucket or database for the checks the server runs at start.
            foreach (
                var checks in services
                    .Where(d =>
                        d.ServiceType == typeof(IHostedService)
                        && d.ImplementationType == typeof(StorageChecksService)
                    )
                    .ToList()
            )
                services.Remove(checks);
            // The tests have no database to keep data protection's keys in, unless the test is about keeping them.
            if (!storedKeys)
                services.Configure<KeyManagementOptions>(options =>
                {
                    options.XmlRepository = new InMemoryXmlRepository();
                });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_webRoot))
            Directory.Delete(_webRoot, recursive: true);
    }

    private static string BuildWebRoot()
    {
        var webRoot = Directory.CreateTempSubdirectory("kungfood-web").FullName;
        Directory.CreateDirectory(Path.Combine(webRoot, "assets"));
        File.WriteAllText(Path.Combine(webRoot, "index.html"), IndexHtml);
        File.WriteAllText(Path.Combine(webRoot, "assets", "app.js"), "console.log('app');");
        return webRoot;
    }
}
