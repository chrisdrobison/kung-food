namespace KungFood.Integration.Tests.HouseholdsApart;

public class ApplicationRole
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_application_role_is_not_a_superuser_and_owns_nothing_and_cannot_read_the_migration_history()
    {
        await using var app = await Databases.Open(System, Databases.AppResource);

        var user = await Databases.QueryScalarAsync<string>(app, "SELECT current_user");
        var superuser = await Databases.QueryScalarAsync<bool>(
            app,
            "SELECT rolsuper FROM pg_roles WHERE rolname = current_user"
        );
        var owned = await Databases.QueryScalarAsync<long>(
            app,
            "SELECT count(*) FROM pg_tables WHERE schemaname = 'public' AND tableowner = current_user"
        );
        var readsHistory = await Databases.QueryScalarAsync<bool>(
            app,
            "SELECT has_table_privilege(current_user, '\"__EFMigrationsHistory\"', 'SELECT')"
        );

        await Assert.That(user).IsEqualTo("kungfood_app");
        await Assert.That(superuser).IsFalse();
        await Assert.That(owned).IsEqualTo(0L);
        await Assert.That(readsHistory).IsFalse();
    }

    [Test]
    public async Task The_api_connects_as_the_application_role()
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);

        var sessions = await Databases.QueryScalarAsync<long>(
            admin,
            "SELECT count(*) FROM pg_stat_activity WHERE application_name = 'kungfood-api'"
        );
        var asOthers = await Databases.QueryScalarAsync<long>(
            admin,
            "SELECT count(*) FROM pg_stat_activity WHERE application_name = 'kungfood-api' AND usename <> 'kungfood_app'"
        );

        await Assert.That(sessions).IsGreaterThan(0L);
        await Assert.That(asOthers).IsEqualTo(0L);
    }
}
