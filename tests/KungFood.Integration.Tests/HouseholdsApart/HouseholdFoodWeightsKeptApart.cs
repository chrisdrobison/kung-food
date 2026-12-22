using KungFood.Domain.Foods;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class HouseholdFoodWeightsKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Two_households_may_weigh_the_same_measure_alike_and_removing_one_removes_only_its_rows()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var weights = scope.ServiceProvider.GetRequiredService<IHouseholdFoodWeightRepository>();
        foreach (var household in new[] { seeded.HouseholdA, seeded.HouseholdB })
            await weights.SaveAsync(household, new HouseholdFoodWeight("flour", "cup", null, 120));

        await weights.RemoveAsync(seeded.HouseholdA, "flour", "tbsp", null);
        await weights.RemoveAsync(seeded.HouseholdB, "flour", "cup", "sifted");

        await Assert.That(await weights.ListAsync(seeded.HouseholdA)).IsEmpty();
        await Assert
            .That(await weights.ListAsync(seeded.HouseholdB))
            .IsEquivalentTo([new HouseholdFoodWeight("flour", "cup", null, 120)]);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "DELETE FROM \"Households\" WHERE \"Id\" = @id",
            ("id", seeded.HouseholdB)
        );
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    admin,
                    "SELECT count(*) FROM \"HouseholdFoodWeights\" WHERE \"HouseholdId\" = @id",
                    ("id", seeded.HouseholdB)
                )
            )
            .IsEqualTo(0L);
    }
}
