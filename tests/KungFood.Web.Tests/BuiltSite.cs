using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Wolverine;

namespace KungFood.Web.Tests;

// The API host with a stand-in for the web app's build output as its web root.
internal sealed class BuiltSite(string environment = "Development") : WebApplicationFactory<Program>
{
    public const string IndexHtml =
        "<!doctype html><html><body><div id=\"app\"></div></body></html>";
    public const string ServerDomain = "kitchen.test";
    public const string Origin = "https://kitchen.test";

    private readonly string _webRoot = BuildWebRoot();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseWebRoot(_webRoot);
        builder.UseSetting("ConnectionStrings:kungfood", "Host=localhost;Database=unused");
        builder.UseSetting("Passkeys:ServerDomain", ServerDomain);
        builder.UseSetting("Passkeys:Origins:0", Origin);
        // The fastest AVIF effort: these tests need the variants to exist, and many are made at once. Imaging tests cover the encoder.
        builder.UseSetting("ImageProcessing:AvifEffort", "0");
        builder.ConfigureServices(services =>
        {
            services.Configure<HealthCheckServiceOptions>(options => options.Registrations.Clear());
            services.DisableAllWolverineMessagePersistence();
            services.RemoveAll<IBlobStore>();
            services.AddSingleton<IBlobStore>(new RemovedBlobs());
            services.RemoveAll<IFoodCatalogue>();
            services.AddSingleton<IFoodCatalogue, InMemoryFoodCatalogue>();
            services.RemoveAll<IHouseholdRepository>();
            services.AddSingleton<IHouseholdRepository>(
                InMemoryHouseholdRepository.WhereEveryHouseholdExists()
            );
            services.RemoveAll<IEaterRepository>();
            services.AddSingleton<IEaterRepository, InMemoryEaterRepository>();
            services.RemoveAll<ICookLogRepository>();
            services.AddScoped<ICookLogRepository, InMemoryCookLogRepository>();
            services.RemoveAll<IShoppingListRepository>();
            services.AddSingleton<IShoppingListRepository, InMemoryShoppingListRepository>();
            services.RemoveAll<ICalendarFeedRepository>();
            services.AddSingleton<ICalendarFeedRepository, InMemoryCalendarFeedRepository>();
            services.RemoveAll<IAccessTokenRepository>();
            services.AddSingleton<IAccessTokenRepository, InMemoryAccessTokenRepository>();
            services.RemoveAll<IWeekPlanRepository>();
            services.AddSingleton<IWeekPlanRepository, InMemoryWeekPlanRepository>();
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
