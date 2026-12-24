using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class DifferentRecipesKeptApart
{
    private static readonly DateTimeOffset At = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private static async Task<Guid> AddRecipeAsync(ContractHost host, Guid household)
    {
        var recipes = await host.GetAsync<IRecipeRepository>();
        var recipe = new Recipe(Guid.CreateVersion7(), "Pie", [], [], At, At, 1);
        await recipes.AddAsync(household, recipe, host.GetAccountId(household));
        return recipe.Id;
    }

    [Test]
    public async Task A_households_pairs_are_seen_and_forgotten_by_it_alone_are_kept_once_and_go_with_their_recipes()
    {
        await using var host = new ContractHost(System);
        var different = await host.GetAsync<IDifferentRecipesRepository>();
        var recipes = await host.GetAsync<IRecipeRepository>();
        var mine = await host.CreateHouseholdAsync();
        var other = await host.CreateHouseholdAsync();
        Guid[] ids =
        [
            await AddRecipeAsync(host, mine),
            await AddRecipeAsync(host, mine),
            await AddRecipeAsync(host, mine),
        ];

        await different.RememberAllAsync(other, ids);
        var keptForNeither = await different.ListAmongAsync(mine, ids);
        await different.RememberAllAsync(mine, [.. ids, Guid.NewGuid()]);
        await different.RememberAllAsync(mine, ids);
        await different.ForgetAllAsync(other, ids);
        var kept = await different.ListAmongAsync(mine, ids);
        var theirs = await different.ListAmongAsync(other, ids);
        await recipes.RemoveAsync(mine, ids[2]);
        var afterRemoval = await different.ListAmongAsync(mine, ids);
        await different.ForgetAllAsync(mine, ids);

        await Assert.That(keptForNeither).IsEmpty();
        await Assert
            .That(kept)
            .IsEquivalentTo([
                new RecipePair(ids[0], ids[1]),
                new RecipePair(ids[0], ids[2]),
                new RecipePair(ids[1], ids[2]),
            ]);
        await Assert.That(theirs).IsEmpty();
        await Assert.That(afterRemoval).IsEquivalentTo([new RecipePair(ids[0], ids[1])]);
        await Assert.That(await different.ListAmongAsync(mine, ids)).IsEmpty();
    }
}
