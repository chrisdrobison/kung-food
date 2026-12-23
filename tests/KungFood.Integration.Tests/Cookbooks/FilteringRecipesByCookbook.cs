using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Cookbooks;

public class FilteringRecipesByCookbook
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<Result<IReadOnlyList<RecipeListing>>> List(
        KungFood.Domain.Households.Caller who,
        Guid cookbookId,
        string? search = null,
        params string[] tags
    ) =>
        await App.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(who, search, tags, cookbookId)
        );

    [Test]
    public async Task The_list_holds_only_the_recipes_of_the_cookbook_and_search_and_tags_narrow_it_further()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = await App.MakeRecipe(sam, "Lentil stew", "weeknight");
        var soup = await App.MakeRecipe(sam, "Lentil soup");
        await App.MakeRecipe(sam, "Lentil salad", "weeknight");
        var cookbook = await App.MakeCookbook(sam, "Sundays");
        await App.Add(sam, cookbook, stew);
        await App.Add(sam, cookbook, soup);

        var all = await List(sam, cookbook.Id);
        var searched = await List(sam, cookbook.Id, "lentil");
        var tagged = await List(sam, cookbook.Id, null, "weeknight");
        var both = await List(sam, cookbook.Id, "soup", "weeknight");

        await Assert
            .That(all.Value.Select(r => r.Title))
            .IsEquivalentTo(["Lentil soup", "Lentil stew"]);
        await Assert
            .That(searched.Value.Select(r => r.Title))
            .IsEquivalentTo(["Lentil soup", "Lentil stew"]);
        await Assert.That(tagged.Value.Select(r => r.Title)).IsEquivalentTo(["Lentil stew"]);
        await Assert.That(both.Value).IsEmpty();
    }

    [Test]
    public async Task The_list_and_search_give_each_recipe_every_cookbook_that_holds_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = await App.MakeRecipe(sam, "Lentil stew");
        var salad = await App.MakeRecipe(sam, "Salad");
        var sundays = await App.MakeCookbook(sam, "Sundays");
        var winter = await App.MakeCookbook(sam, "Winter");
        await App.Add(sam, sundays, stew);
        await App.Add(sam, winter, stew);

        var listed = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam))
        ).Value;
        var searched = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam, "lentil"))
        ).Value;

        await Assert
            .That(listed.Single(r => r.Id == stew.Id).CookbookIds!)
            .IsEquivalentTo([sundays.Id, winter.Id]);
        await Assert.That(searched.Single().CookbookIds!).IsEquivalentTo([sundays.Id, winter.Id]);
        await Assert.That(listed.Single(r => r.Id == salad.Id).CookbookIds).IsNull();
    }

    [Test]
    public async Task A_cookbook_of_another_household_or_one_that_is_gone_is_refused_and_lists_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var other = await App.CreateHouseholdAsync();
        var theirs = await App.MakeCookbook(other, "Theirs");

        var refused = await List(sam, theirs.Id);
        var unknown = await List(sam, Guid.NewGuid());

        await Assert.That(refused.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchCookbook>()).IsTrue();
    }
}
