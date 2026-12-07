using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Wolverine;

namespace KungFood.Web.Tests;

public class ServingTheWebApp
{
    private const string IndexHtml = "<!doctype html><html><body><div id=\"app\"></div></body></html>";

    [Test]
    public async Task A_deep_link_to_a_route_gets_the_apps_index_page()
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/some/route");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(IndexHtml);
    }

    [Test]
    public async Task A_deep_link_containing_a_dot_gets_the_apps_index_page()
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/recipes/1.5-kg-bread");

        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(IndexHtml);
    }

    [Test]
    public async Task Built_assets_are_served_as_files()
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/assets/app.js");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("console.log('app');");
    }

    [Test]
    public async Task An_unknown_api_path_is_not_found_rather_than_the_index_page()
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/api/nope");

        await Assert.That((int)response.StatusCode).IsEqualTo(404);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsNotEqualTo(IndexHtml);
    }

    [Test]
    public async Task Health_endpoints_are_still_served()
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();

        var health = await client.GetAsync("/health");
        var alive = await client.GetAsync("/alive");

        await Assert.That(await health.Content.ReadAsStringAsync()).IsEqualTo("Healthy");
        await Assert.That(await alive.Content.ReadAsStringAsync()).IsEqualTo("Healthy");
    }

    [Test]
    public async Task The_ping_endpoint_answers_with_json()
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/api/ping");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("application/json");
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("{\"message\":\"pong\"}");
    }

    // The API host with a stand-in for the web app's build output as its web root.
    private sealed class BuiltSite : WebApplicationFactory<Program>
    {
        private readonly string _webRoot = Directory.CreateTempSubdirectory("kungfood-web").FullName;

        public BuiltSite()
        {
            Directory.CreateDirectory(Path.Combine(_webRoot, "assets"));
            File.WriteAllText(Path.Combine(_webRoot, "index.html"), IndexHtml);
            File.WriteAllText(Path.Combine(_webRoot, "assets", "app.js"), "console.log('app');");
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseWebRoot(_webRoot);
            builder.UseSetting("ConnectionStrings:kungfood", "Host=localhost;Database=unused");
            builder.ConfigureServices(services =>
            {
                services.Configure<HealthCheckServiceOptions>(options => options.Registrations.Clear());
                services.DisableAllWolverineMessagePersistence();
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(_webRoot))
                Directory.Delete(_webRoot, recursive: true);
        }
    }
}
