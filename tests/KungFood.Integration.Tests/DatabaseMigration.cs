using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Npgsql;

namespace KungFood.Integration.Tests;

public class DatabaseMigration
{
    private const string Migrator = "migrator";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_first_migration_is_recorded_as_applied_once_the_system_has_started()
    {
        var applied = await AppliedMigrations();

        await Assert.That(applied.Any(id => id.EndsWith("_Initial"))).IsTrue();
    }

    [Test]
    public async Task Running_the_migrator_again_on_an_up_to_date_database_applies_nothing_and_succeeds()
    {
        var before = await AppliedMigrations();
        System.App.ResourceNotifications.TryGetCurrentState(Migrator, out var first);
        var firstFinish = first!.Snapshot.StopTimeStamp;

        var result = await System.App.ResourceCommands.ExecuteCommandAsync(Migrator, KnownResourceCommands.StartCommand);
        await System.App.ResourceNotifications.WaitForResourceAsync(
            Migrator,
            e => e.Snapshot.State?.Text == KnownResourceStates.Finished && e.Snapshot.StopTimeStamp > firstFinish);
        System.App.ResourceNotifications.TryGetCurrentState(Migrator, out var second);

        await Assert.That(result.Success).IsTrue();
        await Assert.That(second!.Snapshot.ExitCode).IsEqualTo(0);
        await Assert.That(await AppliedMigrations()).IsEquivalentTo(before);
    }

    [Test]
    public async Task The_migrator_has_finished_successfully_before_the_api_starts()
    {
        System.App.ResourceNotifications.TryGetCurrentState(Migrator, out var migrator);
        System.App.ResourceNotifications.TryGetCurrentState("api", out var api);

        await Assert.That(migrator!.Snapshot.ExitCode).IsEqualTo(0);
        await Assert.That(migrator.Snapshot.StopTimeStamp!.Value).IsLessThanOrEqualTo(api!.Snapshot.StartTimeStamp!.Value);
    }

    private async Task<List<string>> AppliedMigrations()
    {
        var connectionString = await System.App.GetConnectionStringAsync("kungfood");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT \"MigrationId\" FROM \"__EFMigrationsHistory\" ORDER BY \"MigrationId\"", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var ids = new List<string>();
        while (await reader.ReadAsync())
            ids.Add(reader.GetString(0));
        return ids;
    }
}
