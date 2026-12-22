using KungFood.Domain.Pantry;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class PantryKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Two_households_may_name_a_location_alike_and_removing_one_removes_only_its_rows()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var pantry = scope.ServiceProvider.GetRequiredService<IPantryRepository>();
        foreach (var household in new[] { seeded.HouseholdA, seeded.HouseholdB })
        {
            var location = Guid.NewGuid();
            await pantry.UpdateAsync(household, current =>
                PantryRules.AddLocation(current, location, "Freezer").Changed
            );
            await pantry.UpdateAsync(household, current =>
                PantryRules
                    .AddStock(current, location, Guid.NewGuid(), "green-pea", StockState.Have, null)
                    .Changed
            );
        }

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "DELETE FROM \"Households\" WHERE \"Id\" = @id",
            ("id", seeded.HouseholdA)
        );

        foreach (var table in new[] { "Pantries", "PantryLocations", "PantryStocks" })
        {
            var sql = $"SELECT count(*) FROM \"{table}\" WHERE \"HouseholdId\" = @id";
            await Assert
                .That(await Databases.QueryScalarAsync<long>(admin, sql, ("id", seeded.HouseholdA)))
                .IsEqualTo(0L);
            await Assert
                .That(await Databases.QueryScalarAsync<long>(admin, sql, ("id", seeded.HouseholdB)))
                .IsEqualTo(1L);
        }
        await Assert
            .That(
                (await pantry.GetAsync(seeded.HouseholdB)).Locations.Single().Stock.Single().FoodId
            )
            .IsEqualTo("green-pea");
    }
}
