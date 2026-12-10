using Npgsql;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class RowLevelSecurityGuard
{
    private static readonly Dictionary<string, string> NotHouseholdScoped = new()
    {
        ["Accounts"] =
            "An account exists before and across households; sign-in and registration read it with no household.",
        ["AccountPasskeys"] =
            "A passkey belongs to an account, and a sign-in finds it by credential id before any household is known.",
        ["AccountExternalLogins"] =
            "An external login belongs to an account, and a sign-in finds it by provider and subject before any household is known.",
        ["Foods"] =
            "The food catalogue is reference data shared by every household, loaded by the migrator from a checked-in file; the app role can only read it.",
        ["FoodNames"] =
            "Other names of the catalogue foods: the same shared reference data, read only by the app role.",
        ["FoodPortions"] =
            "What amounts of the catalogue foods weigh (USDA averages): the same shared reference data, read only by the app role.",
        ["FoodSeedStates"] =
            "The migrator's record of which seed the catalogue and the search documents were built from; the app role cannot touch it.",
        ["__EFMigrationsHistory"] = "EF Core's own bookkeeping, written by the migrator only.",
    };

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Every_table_in_the_public_schema_has_forced_row_level_security_unless_it_is_listed_as_not_household_data()
    {
        var tables = await Tables();

        var unprotected = tables
            .Where(t =>
                !NotHouseholdScoped.ContainsKey(t.Name)
                && !(t.Forced && t.Enabled && t.Policies > 0)
            )
            .Select(t => t.Name);

        await Assert
            .That(unprotected)
            .IsEmpty()
            .Because(
                "A table of household data needs ENABLE and FORCE ROW LEVEL SECURITY and a policy on the session household. A table that is not household data goes in NotHouseholdScoped with its reason, and in ADR 0013."
            );
    }

    [Test]
    public async Task A_table_with_a_HouseholdId_column_is_never_exempt_and_has_a_forced_policy()
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await using var command = new NpgsqlCommand(
            """
            SELECT c.table_schema, c.table_name
            FROM information_schema.columns c
            WHERE c.column_name = 'HouseholdId'
              AND c.table_schema NOT IN ('pg_catalog', 'information_schema', 'wolverine', 'wolverine_check')
            """,
            admin
        );
        await using var reader = await command.ExecuteReaderAsync();
        var withColumn = new List<(string Schema, string Name)>();
        while (await reader.ReadAsync())
            withColumn.Add((reader.GetString(0), reader.GetString(1)));
        await reader.CloseAsync();

        var tables = await Tables();

        await Assert.That(withColumn).IsNotEmpty();
        await Assert
            .That(withColumn.Where(c => c.Schema != "public"))
            .IsEmpty()
            .Because(
                "Only the public schema is guarded; a household table elsewhere needs the same policy and a guard over its schema."
            );
        await Assert
            .That(withColumn.Select(c => c.Name).Intersect(NotHouseholdScoped.Keys))
            .IsEmpty();
        await Assert
            .That(withColumn.Where(c => !tables.Single(t => t.Name == c.Name).Forced))
            .IsEmpty();
    }

    [Test]
    public async Task A_table_listed_as_not_household_data_still_exists_and_says_why()
    {
        var names = (await Tables()).Select(t => t.Name).ToList();

        await Assert
            .That(NotHouseholdScoped.Keys.Except(names))
            .IsEmpty()
            .Because("The list is stale.");
        await Assert.That(NotHouseholdScoped.Values.Where(string.IsNullOrWhiteSpace)).IsEmpty();
    }

    private async Task<List<TableSecurity>> Tables()
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await using var command = new NpgsqlCommand(
            """
            SELECT c.relname, c.relrowsecurity, c.relforcerowsecurity,
                   (SELECT count(*) FROM pg_policy p WHERE p.polrelid = c.oid)
            FROM pg_class c
            JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p')
            """,
            admin
        );
        await using var reader = await command.ExecuteReaderAsync();
        var tables = new List<TableSecurity>();
        while (await reader.ReadAsync())
            tables.Add(
                new TableSecurity(
                    reader.GetString(0),
                    reader.GetBoolean(1),
                    reader.GetBoolean(2),
                    reader.GetInt64(3)
                )
            );
        return tables;
    }

    private sealed record TableSecurity(string Name, bool Enabled, bool Forced, long Policies);
}
