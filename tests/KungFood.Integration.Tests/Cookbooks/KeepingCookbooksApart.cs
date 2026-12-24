using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Cookbooks;

public class KeepingCookbooksApart
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Another_household_neither_lists_reads_changes_nor_deletes_a_cookbook()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var pie = await App.MakeRecipe(sam, "Pie");
        var theirs = await App.MakeRecipe(alex, "Alex's rice");
        await App.Add(sam, cookbook, pie);

        App.Clock.Set(Noon.AddMinutes(1));
        var alexSees = await App.ListCookbooksAsync(alex);
        var refusals = new[]
        {
            (
                await App.Send<Result<CookbookContents>>(new GetCookbook(alex, cookbook.Id))
            ).ToResult(),
            (
                await App.Send<Result<CookbookListing>>(
                    new UpdateCookbook(alex, cookbook.Id, "Mine now", null)
                )
            ).ToResult(),
            await App.Send<Result>(new AddRecipeToCookbook(alex, cookbook.Id, theirs.Id)),
            await App.Send<Result>(new SetCookbookOrder(alex, cookbook.Id, [pie.Id])),
            await App.Send<Result>(new RemoveRecipeFromCookbook(alex, cookbook.Id, pie.Id)),
            await App.Send<Result>(new DeleteCookbook(alex, cookbook.Id)),
        };

        await Assert.That(alexSees).IsEmpty();
        foreach (var refused in refusals)
            await Assert.That(refused.HasError<NoSuchCookbook>()).IsTrue();
        var samStill = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(samStill.Cookbook.Name).IsEqualTo("Weeknights");
        await Assert.That(samStill.Cookbook.UpdatedAt).IsEqualTo(Noon);
        await Assert.That(samStill.Recipes.Select(r => r.Id)).IsEquivalentTo([pie.Id]);
    }

    [Test]
    public async Task A_recipe_of_another_household_cannot_be_added_and_reads_as_not_found_like_one_that_does_not_exist()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await App.MakeCookbook(alex, "Alex's");
        var pie = await App.MakeRecipe(sam, "Pie");
        await App.Add(sam, await App.MakeCookbook(sam, "Sam's"), pie);

        var added = await App.Send<Result>(new AddRecipeToCookbook(alex, theirs.Id, pie.Id));
        var missing = await App.Send<Result>(
            new AddRecipeToCookbook(alex, theirs.Id, Guid.NewGuid())
        );
        var of = await App.Send<Result<IReadOnlyList<CookbookRef>>>(
            new ListCookbooksOfRecipe(alex, pie.Id)
        );

        await Assert
            .That(added.Errors.Single().GetType())
            .IsEqualTo(missing.Errors.Single().GetType());
        await Assert.That(added.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(of.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await App.OpenCookbookAsync(alex, theirs)).Recipes).IsEmpty();
    }

    [Test]
    public async Task Two_households_may_each_have_a_cookbook_of_the_same_name()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();

        var first = await App.Send<Result<Cookbook>>(new CreateCookbook(sam, "Weeknights", null));
        var second = await App.Send<Result<Cookbook>>(new CreateCookbook(alex, "weeknights", null));

        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(second.IsSuccess).IsTrue();
        await Assert
            .That((await App.ListCookbooksAsync(sam)).Select(c => c.Name))
            .IsEquivalentTo(["Weeknights"]);
        await Assert
            .That((await App.ListCookbooksAsync(alex)).Select(c => c.Name))
            .IsEquivalentTo(["weeknights"]);
    }
}
