using Npgsql;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class RowLevelSecurity
{
    private const string HouseholdSetting = "kungfood.household_id";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_read_that_omits_the_household_filter_returns_only_the_session_households_rows()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await SetHousehold(app, seeded.HouseholdA);

        var eaters = await Databases.Ids(
            app,
            "SELECT \"Id\" FROM \"Eaters\" WHERE \"Id\" IN (@a, @b)",
            ("a", seeded.EaterA),
            ("b", seeded.EaterB)
        );
        var households = await Databases.Ids(
            app,
            "SELECT \"Id\" FROM \"Households\" WHERE \"Id\" IN (@a, @b)",
            ("a", seeded.HouseholdA),
            ("b", seeded.HouseholdB)
        );
        var members = await Databases.Ids(
            app,
            "SELECT \"AccountId\" FROM \"HouseholdMembers\" WHERE \"AccountId\" IN (@a, @b)",
            ("a", seeded.AccountA),
            ("b", seeded.AccountB)
        );

        await Assert.That(eaters).IsEquivalentTo([seeded.EaterA]);
        await Assert.That(households).IsEquivalentTo([seeded.HouseholdA]);
        await Assert.That(members).IsEquivalentTo([seeded.AccountA]);
    }

    [Test]
    public async Task A_write_into_another_household_is_refused()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await SetHousehold(app, seeded.HouseholdA);

        var insert = async () =>
            await Databases.Run(
                app,
                "INSERT INTO \"Eaters\" (\"HouseholdId\", \"Id\", \"Name\", \"DietaryFlags\") VALUES (@household, @id, 'Intruder', '{}')",
                ("household", seeded.HouseholdB),
                ("id", Guid.NewGuid())
            );
        var update = await Databases.Run(
            app,
            "UPDATE \"Eaters\" SET \"Name\" = 'Changed' WHERE \"Id\" = @id",
            ("id", seeded.EaterB)
        );
        var delete = await Databases.Run(
            app,
            "DELETE FROM \"Eaters\" WHERE \"Id\" = @id",
            ("id", seeded.EaterB)
        );
        var moved = async () =>
            await Databases.Run(
                app,
                "UPDATE \"Eaters\" SET \"HouseholdId\" = @other WHERE \"Id\" = @id",
                ("other", seeded.HouseholdB),
                ("id", seeded.EaterA)
            );

        var refused = await Assert.That(insert).Throws<PostgresException>();
        await Assert.That(refused!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
        await Assert.That(update).IsEqualTo(0);
        await Assert.That(delete).IsEqualTo(0);
        var moveRefused = await Assert.That(moved).Throws<PostgresException>();
        await Assert
            .That(moveRefused!.SqlState)
            .IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"Eaters\" WHERE \"Id\" = @id AND \"Name\" = 'B'",
                    ("id", seeded.EaterB)
                )
            )
            .IsEqualTo(1L);
    }

    [Test]
    public async Task With_no_household_set_the_household_tables_show_nothing()
    {
        await Databases.SeedTwoHouseholds(System);
        await using var app = await Databases.Open(System, Databases.AppResource);

        foreach (var table in new[] { "Households", "HouseholdMembers", "Eaters" })
            await Assert
                .That(await Databases.Scalar<long>(app, $"SELECT count(*) FROM \"{table}\""))
                .IsEqualTo(0L);

        var insert = async () =>
            await Databases.Run(
                app,
                "INSERT INTO \"Households\" (\"Id\", \"Name\") VALUES (@id, 'Unscoped')",
                ("id", Guid.NewGuid())
            );
        var refused = await Assert.That(insert).Throws<PostgresException>();
        await Assert.That(refused!.SqlState).IsEqualTo(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Test]
    public async Task A_blank_household_setting_shows_nothing_rather_than_failing()
    {
        await Databases.SeedTwoHouseholds(System);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Databases.Run(app, "SELECT set_config(@name, '', false)", ("name", HouseholdSetting));

        await Assert
            .That(await Databases.Scalar<long>(app, "SELECT count(*) FROM \"Eaters\""))
            .IsEqualTo(0L);
    }

    [Test]
    public async Task The_application_role_cannot_bypass_row_level_security()
    {
        await using var app = await Databases.Open(System, Databases.AppResource);

        var user = await Databases.Scalar<string>(app, "SELECT current_user");
        var superuser = await Databases.Scalar<bool>(
            app,
            "SELECT rolsuper FROM pg_roles WHERE rolname = current_user"
        );
        var bypass = await Databases.Scalar<bool>(
            app,
            "SELECT rolbypassrls FROM pg_roles WHERE rolname = current_user"
        );
        var owned = await Databases.Scalar<long>(
            app,
            "SELECT count(*) FROM pg_tables WHERE schemaname = 'public' AND tableowner = current_user"
        );

        await Assert.That(user).IsNotEqualTo("postgres");
        await Assert.That(superuser).IsFalse();
        await Assert.That(bypass).IsFalse();
        await Assert.That(owned).IsEqualTo(0L);
    }

    [Test]
    public async Task The_api_connects_as_the_application_role()
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);

        var sessions = await Databases.Scalar<long>(
            admin,
            "SELECT count(*) FROM pg_stat_activity WHERE application_name = 'kungfood-api'"
        );
        var asOthers = await Databases.Scalar<long>(
            admin,
            "SELECT count(*) FROM pg_stat_activity WHERE application_name = 'kungfood-api' AND usename <> 'kungfood_app'"
        );

        await Assert.That(sessions).IsGreaterThan(0L);
        await Assert.That(asOthers).IsEqualTo(0L);
    }

    private static Task SetHousehold(NpgsqlConnection connection, Guid household) =>
        Databases.Run(
            connection,
            "SELECT set_config(@name, @id, false)",
            ("name", HouseholdSetting),
            ("id", household.ToString())
        );
}
