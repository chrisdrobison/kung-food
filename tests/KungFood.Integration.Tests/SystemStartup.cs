using Aspire.Hosting.Testing;
using Npgsql;

namespace KungFood.Integration.Tests;

public class SystemStartup
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_api_health_endpoint_reports_healthy_once_the_system_has_started()
    {
        using var client = System.App.CreateHttpClient("api");

        var response = await client.GetAsync("/health");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("Healthy");
    }

    [Test]
    public async Task The_web_app_serves_its_page_and_reaches_the_api_through_the_dev_server()
    {
        using var client = System.App.CreateHttpClient("web");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));

        var page = await client.GetStringAsync("/", timeout.Token);
        var providers = await client.GetAsync("/api/auth/providers", timeout.Token);

        await Assert.That(page).Contains("<div id=\"app\">");
        await Assert.That((int)providers.StatusCode).IsEqualTo(200);
        await Assert
            .That(await providers.Content.ReadAsStringAsync(timeout.Token))
            .Contains("\"google\"");
    }

    [Test]
    public async Task The_database_has_the_extensions_the_application_needs()
    {
        var connectionString = await System.App.GetConnectionStringAsync("kungfood");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT extname FROM pg_extension", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var installed = new List<string>();
        while (await reader.ReadAsync())
            installed.Add(reader.GetString(0));

        await Assert
            .That(installed)
            .Contains("citext")
            .And.Contains("pg_trgm")
            .And.Contains("unaccent")
            .And.Contains("vector");
    }

    [Test]
    public async Task One_system_is_started_for_the_whole_test_session()
    {
        await Assert.That(RunningSystem.Starts).IsEqualTo(1);
        await Assert.That(System.StartupTime).IsGreaterThan(TimeSpan.Zero);
    }
}
