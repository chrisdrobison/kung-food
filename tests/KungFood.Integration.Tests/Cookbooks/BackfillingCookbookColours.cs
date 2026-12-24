using Aspire.Hosting.Testing;
using KungFood.DataSources.Postgres;
using KungFood.Integration.Tests.HouseholdsApart;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace KungFood.Integration.Tests.Cookbooks;

/// <summary>The colours the migration gives the cookbooks made before there were colours, on a database of its own.</summary>
public class BackfillingCookbookColours
{
    private const string Before = "ShoppingItemChangedAmount";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Each_households_cookbooks_get_the_colours_in_order_by_when_they_were_made()
    {
        var name = $"backfill_{Guid.NewGuid():N}";
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(admin, $"""CREATE DATABASE "{name}" """);
        try
        {
            var connectionString = new NpgsqlConnectionStringBuilder(
                await System.App.GetConnectionStringAsync(Databases.AdminResource)
            )
            {
                Database = name,
                Pooling = false,
            }.ConnectionString;
            await using var db = new KungFoodDbContext(
                new DbContextOptionsBuilder<KungFoodDbContext>().UseNpgsql(connectionString).Options
            );
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(Before);
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            var (one, other) = (Guid.NewGuid(), Guid.NewGuid());
            await Databases.Run(
                connection,
                """
                INSERT INTO "Households" ("Id", "Name") VALUES (@one, 'One'), (@other, 'Other');
                INSERT INTO "Cookbooks" ("HouseholdId", "Id", "Name", "NameKey", "CreatedAt", "UpdatedAt")
                SELECT @one, gen_random_uuid(), 'Book ' || n, 'book ' || n, timestamptz '2026-01-01' + make_interval(days => 10 - n), now()
                FROM generate_series(1, 7) AS n;
                INSERT INTO "Cookbooks" ("HouseholdId", "Id", "Name", "NameKey", "CreatedAt", "UpdatedAt")
                VALUES (@other, gen_random_uuid(), 'Alone', 'alone', now(), now());
                """,
                ("one", one),
                ("other", other)
            );

            await migrator.MigrateAsync();

            var colours = await Databases.QueryScalarAsync<string>(
                connection,
                """SELECT string_agg("Colour", ',' ORDER BY "CreatedAt") FROM "Cookbooks" WHERE "HouseholdId" = @one""",
                ("one", one)
            );
            var alone = await Databases.QueryScalarAsync<string>(
                connection,
                """SELECT "Colour" FROM "Cookbooks" WHERE "HouseholdId" = @other""",
                ("other", other)
            );
            await Assert.That(colours).IsEqualTo("Green,Rust,Saffron,Blue,Cream,Plum,Green");
            await Assert.That(alone).IsEqualTo("Green");
        }
        finally
        {
            await Databases.Run(admin, $"""DROP DATABASE "{name}" WITH (FORCE)""");
        }
    }
}
