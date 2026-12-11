using KungFood.Domain.Eaters;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class EaterFoodExclusionsUnderRowLevelSecurity
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_list_comes_back_as_kept_can_be_replaced_and_goes_with_the_eater()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var eaters = scope.ServiceProvider.GetRequiredService<IEaterRepository>();
        var robin = new Eater(Guid.NewGuid(), "Robin", null, [])
        {
            FoodExclusions =
            [
                new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy),
                new EaterFoodExclusion("mushroom", FoodExclusionKind.Avoids),
            ],
        };

        await eaters.SaveAsync(seeded.HouseholdA, robin);

        var read = await eaters.FindAsync(seeded.HouseholdA, robin.Id);
        await Assert
            .That(read!.FoodExclusions.Select(f => (f.FoodId, f.Kind)))
            .IsEquivalentTo([
                ("peanut", FoodExclusionKind.Allergy),
                ("mushroom", FoodExclusionKind.Avoids),
            ]);

        await eaters.SaveAsync(
            seeded.HouseholdA,
            robin with
            {
                FoodExclusions =
                [
                    new EaterFoodExclusion("peanut", FoodExclusionKind.Avoids),
                    new EaterFoodExclusion("green-onion", FoodExclusionKind.Allergy),
                ],
            }
        );

        var replaced = await eaters.ListAsync(seeded.HouseholdA);
        await Assert
            .That(
                replaced
                    .Single(e => e.Id == robin.Id)
                    .FoodExclusions.Select(f => (f.FoodId, f.Kind))
            )
            .IsEquivalentTo([
                ("peanut", FoodExclusionKind.Avoids),
                ("green-onion", FoodExclusionKind.Allergy),
            ]);

        await Assert.That(await eaters.RemoveAsync(seeded.HouseholdA, robin.Id)).IsTrue();
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"EaterFoodExclusions\" WHERE \"EaterId\" = @id",
                    ("id", robin.Id)
                )
            )
            .IsEqualTo(0L);
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_cannot_change_or_remove_it()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var eaters = scope.ServiceProvider.GetRequiredService<IEaterRepository>();
        var robin = new Eater(Guid.NewGuid(), "Robin", null, [])
        {
            FoodExclusions = [new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)],
        };
        await eaters.SaveAsync(seeded.HouseholdA, robin);

        var theirs = await eaters.FindAsync(seeded.HouseholdB, robin.Id);
        await eaters.SaveAsync(seeded.HouseholdB, robin with { FoodExclusions = [] });
        var removed = await eaters.RemoveAsync(seeded.HouseholdB, robin.Id);

        await Assert.That(theirs).IsNull();
        await Assert.That(removed).IsTrue();
        await Assert
            .That((await eaters.ListAsync(seeded.HouseholdB)).SelectMany(e => e.FoodExclusions))
            .IsEmpty();
        var kept = await eaters.FindAsync(seeded.HouseholdA, robin.Id);
        await Assert.That(kept!.FoodExclusions.Single().FoodId).IsEqualTo("peanut");
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(await Databases.Scalar<long>(app, "SELECT count(*) FROM \"EaterFoodExclusions\""))
            .IsEqualTo(0L);
    }
}
