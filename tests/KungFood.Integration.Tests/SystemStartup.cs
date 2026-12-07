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

        await Assert.That(installed).Contains("citext").And.Contains("pg_trgm").And.Contains("unaccent").And.Contains("vector");
    }
}
