using Aspire.Hosting.Testing;
using Npgsql;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public static class Databases
{
    public const string AdminResource = "kungfood";

    public const string AppResource = "kungfood-app";

    public static async Task<NpgsqlConnection> Open(RunningSystem system, string resource)
    {
        var connection = new NpgsqlConnection(await system.App.GetConnectionStringAsync(resource));
        await connection.OpenAsync();
        return connection;
    }

    public static async Task<int> Run(
        NpgsqlConnection connection,
        string sql,
        params (string Name, object Value)[] parameters
    )
    {
        await using var command = Command(connection, sql, parameters);
        return await command.ExecuteNonQueryAsync();
    }

    public static async Task<T> Scalar<T>(
        NpgsqlConnection connection,
        string sql,
        params (string Name, object Value)[] parameters
    )
    {
        await using var command = Command(connection, sql, parameters);
        return await command.ExecuteScalarAsync() is { } value and not DBNull ? (T)value : default!;
    }

    public static async Task<List<Guid>> Ids(
        NpgsqlConnection connection,
        string sql,
        params (string Name, object Value)[] parameters
    )
    {
        await using var command = Command(connection, sql, parameters);
        await using var reader = await command.ExecuteReaderAsync();
        var ids = new List<Guid>();
        while (await reader.ReadAsync())
            ids.Add(reader.GetGuid(0));
        return ids;
    }

    public static async Task<TwoHouseholds> SeedTwoHouseholds(RunningSystem system)
    {
        var seeded = new TwoHouseholds(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid()
        );
        await using var admin = await Open(system, AdminResource);
        foreach (
            var (household, eater, account, name) in new[]
            {
                (seeded.HouseholdA, seeded.EaterA, seeded.AccountA, "A"),
                (seeded.HouseholdB, seeded.EaterB, seeded.AccountB, "B"),
            }
        )
        {
            await Run(
                admin,
                "INSERT INTO \"Accounts\" (\"Id\", \"Email\", \"DisplayName\") VALUES (@account, @email, @name)",
                ("account", account),
                ("email", $"{account}@example.test"),
                ("name", name)
            );
            await Run(
                admin,
                "INSERT INTO \"Households\" (\"Id\", \"Name\") VALUES (@household, @name)",
                ("household", household),
                ("name", name)
            );
            await Run(
                admin,
                "INSERT INTO \"HouseholdMembers\" (\"HouseholdId\", \"AccountId\", \"Role\") VALUES (@household, @account, 'Owner')",
                ("household", household),
                ("account", account)
            );
            await Run(
                admin,
                "INSERT INTO \"Eaters\" (\"HouseholdId\", \"Id\", \"Name\", \"DietaryFlags\") VALUES (@household, @eater, @name, '{}')",
                ("household", household),
                ("eater", eater),
                ("name", name)
            );
        }

        return seeded;
    }

    private static NpgsqlCommand Command(
        NpgsqlConnection connection,
        string sql,
        (string Name, object Value)[] parameters
    )
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return command;
    }
}
