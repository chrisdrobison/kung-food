using Aspire.Hosting.Testing;
using Npgsql;

namespace KungFood.Integration.Tests;

public class MessagingStorage
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_api_is_healthy_with_messaging_enabled()
    {
        using var client = System.App.CreateHttpClient("api");

        var response = await client.GetAsync("/health");

        await Assert.That(response.IsSuccessStatusCode).IsTrue();
    }

    [Test]
    public async Task The_migrator_has_created_the_message_storage_tables()
    {
        await using var connection = new NpgsqlConnection(
            await System.App.GetConnectionStringAsync("kungfood")
        );
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'wolverine'",
            connection
        );
        await using var reader = await command.ExecuteReaderAsync();
        var tables = new List<string>();
        while (await reader.ReadAsync())
            tables.Add(reader.GetString(0));

        await Assert.That(tables).Contains("wolverine_incoming_envelopes");
        await Assert.That(tables).Contains("wolverine_outgoing_envelopes");
    }
}
