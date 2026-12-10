using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Cookbooks;

public class KeepingCookbooksApart
{
    [Test]
    public async Task Another_household_neither_lists_reads_changes_nor_deletes_a_cookbook()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var cookbook = await CollectingRecipesInCookbooks.MakeCookbook(system, sam, "Weeknights");
        var pie = await CollectingRecipesInCookbooks.MakeRecipe(system, sam, "Pie");
        await CollectingRecipesInCookbooks.Add(system, sam, cookbook, pie);

        var alexSees = await system.Send<IReadOnlyList<CookbookListing>>(
            new ListCookbooks(alex.Caller)
        );
        var read = await system.Send<Result<CookbookContents>>(
            new GetCookbook(alex.Caller, cookbook.Id)
        );
        var renamed = await system.Send<Result<Cookbook>>(
            new UpdateCookbook(alex.Caller, cookbook.Id, "Mine now", null)
        );
        var ordered = await system.Send<Result>(
            new SetCookbookOrder(alex.Caller, cookbook.Id, [pie.Id])
        );
        var removedRecipe = await system.Send<Result>(
            new RemoveRecipeFromCookbook(alex.Caller, cookbook.Id, pie.Id)
        );
        var deleted = await system.Send<Result>(new DeleteCookbook(alex.Caller, cookbook.Id));

        await Assert.That(alexSees).IsEmpty();
        foreach (
            var refused in new[]
            {
                read.ToResult(),
                renamed.ToResult(),
                ordered,
                removedRecipe,
                deleted,
            }
        )
            await Assert.That(refused.HasError<NoSuchCookbook>()).IsTrue();
        var samStill = await CollectingRecipesInCookbooks.Opened(system, sam, cookbook);
        await Assert.That(samStill.Cookbook.Name).IsEqualTo("Weeknights");
        await Assert.That(samStill.Recipes.Select(r => r.Id)).IsEquivalentTo([pie.Id]);
    }

    [Test]
    public async Task A_recipe_of_another_household_cannot_be_added_and_reads_as_not_found_like_one_that_does_not_exist()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var theirs = await CollectingRecipesInCookbooks.MakeCookbook(system, alex, "Alex's");
        var pie = await CollectingRecipesInCookbooks.MakeRecipe(system, sam, "Pie");

        var added = await system.Send<Result>(
            new AddRecipeToCookbook(alex.Caller, theirs.Id, pie.Id)
        );
        var missing = await system.Send<Result>(
            new AddRecipeToCookbook(alex.Caller, theirs.Id, Guid.NewGuid())
        );
        var of = await system.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(alex.Caller, pie.Id)
        );

        await Assert
            .That(added.Errors.Single().GetType())
            .IsEqualTo(missing.Errors.Single().GetType());
        await Assert.That(added.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(of.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That((await CollectingRecipesInCookbooks.Opened(system, alex, theirs)).Recipes)
            .IsEmpty();
    }

    [Test]
    public async Task Two_households_may_each_have_a_cookbook_of_the_same_name()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");

        var first = await system.Send<Result<Cookbook>>(
            new CreateCookbook(sam.Caller, "Weeknights", null)
        );
        var second = await system.Send<Result<Cookbook>>(
            new CreateCookbook(alex.Caller, "weeknights", null)
        );

        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(second.IsSuccess).IsTrue();
        await Assert.That(first.Value.Id).IsNotEqualTo(second.Value.Id);
    }
}
