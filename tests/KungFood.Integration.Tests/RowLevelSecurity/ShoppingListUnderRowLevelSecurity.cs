using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class ShoppingListUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Items_and_their_contributions_come_back_as_kept_and_can_be_changed()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var shopping = scope.ServiceProvider.GetRequiredService<IShoppingListRepository>();
        var recipe = Guid.NewGuid();

        await Assert.That((await shopping.GetAsync(seeded.HouseholdA)).Items).IsEmpty();
        await shopping.UpdateAsync(seeded.HouseholdA, list =>
            ShoppingListRules.Add(list, [Flour(recipe, 200)], Saved)
        );

        var read = (await shopping.GetAsync(seeded.HouseholdA)).Items.Single();
        await Assert.That(read.FoodId).IsEqualTo("flour");
        await Assert.That(read.Checked).IsFalse();
        var contribution = read.Contributions.Single();
        await Assert.That(contribution.RecipeId).IsEqualTo(recipe);
        await Assert.That(contribution.RecipeTitle).IsEqualTo("Bread");
        await Assert.That(contribution.Quantity).IsEqualTo(Grams(200));

        await shopping.UpdateAsync(seeded.HouseholdA, list =>
            ShoppingListRules.SetChecked(list, read.Id, true)
        );
        await Assert
            .That((await shopping.GetAsync(seeded.HouseholdA)).Items.Single().Checked)
            .IsTrue();

        var unchanged = await shopping.UpdateAsync(seeded.HouseholdA, _ => null);
        await Assert.That(unchanged).IsNull();
        await Assert.That((await shopping.GetAsync(seeded.HouseholdA)).Items.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_its_own_list_is_separate()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var shopping = scope.ServiceProvider.GetRequiredService<IShoppingListRepository>();
        await shopping.UpdateAsync(seeded.HouseholdA, list =>
            ShoppingListRules.Add(list, [Flour(Guid.NewGuid(), 200)], Saved)
        );

        await Assert.That((await shopping.GetAsync(seeded.HouseholdB)).Items).IsEmpty();
        await shopping.UpdateAsync(seeded.HouseholdB, list =>
            ShoppingListRules.Add(list, [Flour(Guid.NewGuid(), 50)], Saved)
        );
        await shopping.UpdateAsync(seeded.HouseholdB, list => ShoppingListRules.ClearChecked(list));

        var a = (await shopping.GetAsync(seeded.HouseholdA)).Items.Single();
        var b = (await shopping.GetAsync(seeded.HouseholdB)).Items.Single();
        await Assert.That(a.Contributions.Single().Quantity).IsEqualTo(Grams(200));
        await Assert.That(b.Contributions.Single().Quantity).IsEqualTo(Grams(50));
        await Assert.That(b.Id).IsNotEqualTo(a.Id);

        await using var app = await Databases.Open(System, Databases.AppResource);
        foreach (var table in new[] { "ShoppingLists", "ShoppingItems", "ShoppingContributions" })
            await Assert
                .That(await Databases.Scalar<long>(app, $"SELECT count(*) FROM \"{table}\""))
                .IsEqualTo(0L);
    }

    [Test]
    public async Task Removing_a_household_removes_its_list_items_and_contributions_and_not_the_others()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var shopping = scope.ServiceProvider.GetRequiredService<IShoppingListRepository>();
        foreach (var household in new[] { seeded.HouseholdA, seeded.HouseholdB })
            await shopping.UpdateAsync(household, list =>
                ShoppingListRules.Add(list, [Flour(Guid.NewGuid(), 200)], Saved)
            );

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Databases.Run(
            admin,
            "DELETE FROM \"Households\" WHERE \"Id\" = @id",
            ("id", seeded.HouseholdA)
        );

        foreach (var table in new[] { "ShoppingLists", "ShoppingItems", "ShoppingContributions" })
        {
            var sql = $"SELECT count(*) FROM \"{table}\" WHERE \"HouseholdId\" = @id";
            await Assert
                .That(await Databases.Scalar<long>(admin, sql, ("id", seeded.HouseholdA)))
                .IsEqualTo(0L);
            await Assert
                .That(await Databases.Scalar<long>(admin, sql, ("id", seeded.HouseholdB)))
                .IsEqualTo(1L);
        }
    }

    private static Quantity Grams(long amount) => Quantity.Exact(amount, Unit.Find("g"));

    private static ShoppingEntry Flour(Guid recipe, long grams) =>
        new(
            "flour",
            "Flour",
            new ShoppingContribution(
                Guid.NewGuid(),
                recipe,
                "Bread",
                $"{grams} g flour",
                Grams(grams),
                Rational.One
            )
        );
}
