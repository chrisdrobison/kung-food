namespace KungFood.Integration.Tests.HouseholdsApart;

public class NoRowLevelSecurity
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_migrated_database_has_no_row_level_security_policy_or_setting_function()
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);

        var tables = await Databases.QueryScalarAsync<long>(
            admin,
            """
            SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'public' AND (c.relrowsecurity OR c.relforcerowsecurity)
            """
        );
        var policies = await Databases.QueryScalarAsync<long>(
            admin,
            "SELECT count(*) FROM pg_policy"
        );
        var functions = await Databases.QueryScalarAsync<long>(
            admin,
            """
            SELECT count(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace
            WHERE n.nspname = 'public' AND p.proname LIKE 'kungfood\_%'
            """
        );

        await Assert
            .That(tables + policies + functions)
            .IsEqualTo(0L)
            .Because(
                "Households are kept apart by the context's query filter and write check (ADR 0065); a migration must not bring row-level security back."
            );
    }
}
