using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Recipes;

public class KeepingRecipesApart
{
    [Test]
    public async Task A_member_of_another_household_neither_reads_nor_lists_the_recipe()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var created = await system.Send<Result<Recipe>>(
            new CreateRecipe(sam.Caller, "Sam's chili", [], [])
        );

        var alexLists = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(alex.Caller))
        ).Value;
        var alexReads = await system.Send<Result<Recipe>>(
            new GetRecipe(alex.Caller, created.Value.Id)
        );
        var samLists = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam.Caller))
        ).Value;

        await Assert.That(alexLists).IsEmpty();
        await Assert.That(alexReads.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(samLists.Select(r => r.Id)).IsEquivalentTo([created.Value.Id]);
    }

    [Test]
    public async Task A_recipe_that_does_not_exist_is_refused_the_same_way_as_another_household_s()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var created = await system.Send<Result<Recipe>>(
            new CreateRecipe(sam.Caller, "Chili", [], [])
        );

        var someoneElses = await system.Send<Result<Recipe>>(
            new GetRecipe(alex.Caller, created.Value.Id)
        );
        var missing = await system.Send<Result<Recipe>>(new GetRecipe(alex.Caller, Guid.NewGuid()));

        await Assert
            .That(missing.Errors.Single().GetType())
            .IsEqualTo(someoneElses.Errors.Single().GetType());
        await Assert
            .That(missing.Errors.Single().Message)
            .IsEqualTo(someoneElses.Errors.Single().Message);
    }
}
