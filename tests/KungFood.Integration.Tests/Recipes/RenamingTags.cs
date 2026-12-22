using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class RenamingTags
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<Recipe> Create(Caller who, string title, params string[] tags) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(who, title, [], [], Facts: new RecipeFactsInput(Tags: tags))
            )
        ).Value;

    private Task<Result<RecipeTagCount>> Rename(Caller who, string from, string to) =>
        App.Send<Result<RecipeTagCount>>(new RenameTag(who, from, to));

    private async Task<Recipe> Read(Caller who, Recipe recipe) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(who, recipe.Id))).Value;

    private async Task<IReadOnlyList<RecipeListing>> ListRecipesAsync(
        Caller who,
        string? search = null,
        params string[] tags
    ) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who, search, tags))
        ).Value;

    private async Task<string> JoinTagsAsync(Caller who) =>
        string.Join(
            ", ",
            (await App.Send<IReadOnlyList<RecipeTagCount>>(new ListRecipeTags(who))).Select(t =>
                $"{t.Label} {t.Count}"
            )
        );

    [Test]
    public async Task Every_recipe_with_the_tag_has_the_new_one_in_the_same_place_as_a_new_version()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await Create(sam, "Chili", "quick", "Weeknight", "spicy");
        var stew = await Create(sam, "Stew", "weeknight");
        var toast = await Create(sam, "Toast", "quick");

        var renamed = await Rename(sam, "weeknight", "Dinner");

        await Assert.That(renamed.Value).IsEqualTo(new RecipeTagCount("Dinner", 2));
        await Assert
            .That(string.Join("|", (await Read(sam, chili)).Tags))
            .IsEqualTo("quick|Dinner|spicy");
        await Assert.That(string.Join("|", (await Read(sam, stew)).Tags)).IsEqualTo("Dinner");
        var untouched = await Read(sam, toast);
        await Assert.That(string.Join("|", untouched.Tags)).IsEqualTo("quick");
        await Assert.That(untouched.Version).IsEqualTo(1);
        await Assert.That((await Read(sam, chili)).Version).IsEqualTo(2);
        await Assert.That(await JoinTagsAsync(sam)).IsEqualTo("Dinner 2, quick 2, spicy 1");
    }

    [Test]
    public async Task The_history_shows_the_old_tag_removed_and_the_new_one_added()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await Create(sam, "Chili", "weeknight");
        await Rename(sam, "weeknight", "dinner");

        var changes = (
            await App.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(sam, chili.Id, 1, 2)
            )
        ).Value;

        await Assert
            .That(changes.OfType<TagRemoved>().Select(c => c.Label))
            .IsEquivalentTo(["weeknight"]);
        await Assert
            .That(changes.OfType<TagAdded>().Select(c => c.Label))
            .IsEquivalentTo(["dinner"]);
    }

    [Test]
    public async Task The_filter_and_the_search_follow_the_new_name_and_forget_the_old_one()
    {
        var sam = await App.CreateHouseholdAsync();
        await Create(sam, "Chili", "weeknight");
        await Rename(sam, "weeknight", "supper");

        await Assert.That(await ListRecipesAsync(sam, null, "supper")).HasSingleItem();
        await Assert.That(await ListRecipesAsync(sam, null, "weeknight")).IsEmpty();
        var found = await ListRecipesAsync(sam, "supper");
        await Assert.That(found.Single().Match?.Kind).IsEqualTo(RecipeMatchKind.Tag);
        await Assert.That(await ListRecipesAsync(sam, "weeknight")).IsEmpty();
    }

    [Test]
    public async Task Renaming_to_the_name_of_another_tag_merges_them_and_each_recipe_has_the_survivor_once()
    {
        var sam = await App.CreateHouseholdAsync();
        var both = await Create(sam, "Chili", "Dinner", "weeknight");
        var only = await Create(sam, "Stew", "weeknight");
        var already = await Create(sam, "Pasta", "Dinner");

        var merged = await Rename(sam, "weeknight", "DINNER");

        await Assert.That(merged.Value).IsEqualTo(new RecipeTagCount("Dinner", 3));
        await Assert.That(string.Join("|", (await Read(sam, both)).Tags)).IsEqualTo("Dinner");
        await Assert.That(string.Join("|", (await Read(sam, only)).Tags)).IsEqualTo("Dinner");
        await Assert.That((await Read(sam, already)).Version).IsEqualTo(1);
        await Assert.That(await JoinTagsAsync(sam)).IsEqualTo("Dinner 3");
    }

    [Test]
    public async Task Renaming_a_tag_to_its_own_name_in_other_case_changes_its_spelling_only()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await Create(sam, "Chili", "weeknight");

        var renamed = await Rename(sam, "weeknight", "Weeknight");

        await Assert.That(renamed.Value).IsEqualTo(new RecipeTagCount("Weeknight", 1));
        await Assert.That(string.Join("|", (await Read(sam, chili)).Tags)).IsEqualTo("Weeknight");
    }

    [Test]
    public async Task The_old_tag_is_found_ignoring_case_and_accents_and_the_new_name_is_tidied()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await Create(sam, "Soup", "Crème fraîche");

        var renamed = await Rename(sam, "  CREME   fraiche ", "  one \n pot ");

        await Assert.That(renamed.Value).IsEqualTo(new RecipeTagCount("one pot", 1));
        await Assert.That(string.Join("|", (await Read(sam, soup)).Tags)).IsEqualTo("one pot");
    }

    [Test]
    public async Task The_same_tag_in_another_household_is_left_alone()
    {
        var (sam, kim) = await App.CreateTwoHouseholdsAsync();
        await Create(sam, "Chili", "weeknight");
        var theirs = await Create(kim, "Curry", "weeknight");

        await Rename(sam, "weeknight", "dinner");

        await Assert.That(string.Join("|", (await Read(kim, theirs)).Tags)).IsEqualTo("weeknight");
        await Assert.That((await Read(kim, theirs)).Version).IsEqualTo(1);
        await Assert.That(await JoinTagsAsync(kim)).IsEqualTo("weeknight 1");
        await Assert.That(await JoinTagsAsync(sam)).IsEqualTo("dinner 1");
    }

    [Test]
    public async Task A_tag_the_household_does_not_have_is_refused_even_when_another_household_has_it()
    {
        var (sam, kim) = await App.CreateTwoHouseholdsAsync();
        await Create(kim, "Curry", "weeknight");

        var refused = await Rename(sam, "weeknight", "dinner");

        await Assert.That(refused.HasError<NoSuchTag>()).IsTrue();
        await Assert.That(await JoinTagsAsync(kim)).IsEqualTo("weeknight 1");
    }

    [Test]
    [Arguments("", TagProblem.Blank)]
    [Arguments("   ", TagProblem.Blank)]
    [Arguments("quick, easy", TagProblem.HasComma)]
    [Arguments("bad\u0007bell", TagProblem.HasControlCharacter)]
    public async Task A_new_name_that_is_not_a_tag_is_refused_and_nothing_changes(
        string name,
        TagProblem problem
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await Create(sam, "Chili", "weeknight");

        var refused = await Rename(sam, "weeknight", name);

        await Assert
            .That(refused.Errors.OfType<TagNameInvalid>().Single().Problem)
            .IsEqualTo(problem);
        await Assert.That((await Read(sam, chili)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task A_new_name_over_forty_characters_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        await Create(sam, "Chili", "weeknight");

        var refused = await Rename(sam, "weeknight", new string('t', 41));

        await Assert
            .That(refused.Errors.OfType<TagNameInvalid>().Single().Problem)
            .IsEqualTo(TagProblem.TooLong);
    }
}
