using FluentResults;
using KungFood.Application.CookbookActivity;
using KungFood.Application.Recipes;
using KungFood.Domain.CookbookActivity;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class SettingARecipesTags
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<RecipeTagsSet>> SetTagsAsync(Caller who, Guid id, params string[] tags) =>
        App.Send<Result<RecipeTagsSet>>(new SetRecipeTags(who, id, tags));

    private async Task<Recipe> SaveStewAsync(Caller who) =>
        (await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(who))).Recipe.Recipe;

    private async Task<Recipe> ReadAsync(Caller who, Guid id) =>
        (await AssistantRecipes.Read(App, who, id)).Value;

    private async Task<IReadOnlyList<RecipeChange>> CompareFirstTwoVersionsAsync(
        Caller who,
        Guid id
    ) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(who, id, 1, 2)
            )
        ).Value;

    [Test]
    public async Task The_recipe_has_the_tags_given_tidied_and_in_order_as_a_new_version_and_the_answer_says_what_they_were()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = await SaveStewAsync(sam);

        var set = (await SetTagsAsync(sam, stew.Id, " quick ", "", "one \n pan", "dinner")).Value;

        await Assert.That(string.Join("|", set.Tags)).IsEqualTo("quick|one pan|dinner");
        await Assert.That(string.Join("|", set.Before)).IsEqualTo("dinner|Soup");
        await Assert.That(set.Title).IsEqualTo("Smoky lentil stew");
        await Assert.That(set.Version).IsEqualTo(2);
        var read = await ReadAsync(sam, stew.Id);
        await Assert.That(string.Join("|", read.Tags)).IsEqualTo("quick|one pan|dinner");
        await Assert.That(read.Version).IsEqualTo(2);
    }

    [Test]
    public async Task Only_the_tags_change_and_every_line_and_step_keeps_its_id()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = await SaveStewAsync(sam);
        var before = await ReadAsync(sam, stew.Id);

        await SetTagsAsync(sam, stew.Id, "quick");

        var after = await ReadAsync(sam, stew.Id);
        await Assert
            .That(after.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Id))
            .IsEquivalentTo(before.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Id));
        await Assert
            .That(after.StepGroups.SelectMany(g => g.Steps).Select(s => s.Id))
            .IsEquivalentTo(before.StepGroups.SelectMany(g => g.Steps).Select(s => s.Id));
        var changes = await CompareFirstTwoVersionsAsync(sam, stew.Id);
        await Assert
            .That(changes.OfType<TagRemoved>().Select(c => c.Label))
            .IsEquivalentTo(["dinner", "Soup"]);
        await Assert
            .That(changes.OfType<TagAdded>().Select(c => c.Label))
            .IsEquivalentTo(["quick"]);
        await Assert.That(changes.Count).IsEqualTo(3);
    }

    [Test]
    public async Task No_tags_removes_them_all()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = await SaveStewAsync(sam);

        var set = (await SetTagsAsync(sam, stew.Id)).Value;

        await Assert.That(set.Tags).IsEmpty();
        await Assert.That((await ReadAsync(sam, stew.Id)).Tags).IsEmpty();
    }

    [Test]
    public async Task The_tags_the_recipe_has_already_make_no_new_version()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = await SaveStewAsync(sam);

        var set = (await SetTagsAsync(sam, stew.Id, "dinner", "Soup")).Value;

        await Assert.That(set.Version).IsEqualTo(1);
        await Assert.That((await ReadAsync(sam, stew.Id)).Version).IsEqualTo(1);
    }

    [Test]
    [Arguments("quick, easy", TagProblem.HasComma, "tags[1]")]
    [Arguments("DINNER", TagProblem.Duplicate, "tags[1]")]
    public async Task A_tag_that_is_not_valid_is_refused_by_its_place_and_nothing_changes(
        string tag,
        TagProblem problem,
        string field
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = await SaveStewAsync(sam);

        var refused = await SetTagsAsync(sam, stew.Id, "dinner", tag);

        var invalid = refused.Errors.OfType<RecipeTagInvalid>().Single();
        await Assert.That(invalid.Problem).IsEqualTo(problem);
        await Assert.That(invalid.Field).IsEqualTo(field);
        await Assert.That((await ReadAsync(sam, stew.Id)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task A_recipe_of_another_household_is_no_such_recipe_and_keeps_its_tags()
    {
        var (sam, kim) = await App.CreateTwoHouseholdsAsync();
        var theirs = await SaveStewAsync(kim);

        var refused = await SetTagsAsync(sam, theirs.Id, "quick");

        await Assert.That(refused.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That(string.Join("|", (await ReadAsync(kim, theirs.Id)).Tags))
            .IsEqualTo("dinner|Soup");
    }

    [Test]
    public async Task It_adds_nothing_to_the_activity_of_a_cookbook_that_holds_the_recipe()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var stew = await SaveStewAsync(sam);
        await App.Add(sam, cookbook, stew);

        await SetTagsAsync(sam, stew.Id, "quick");

        var activity = (
            await App.Send<Result<IReadOnlyList<CookbookActivityEntryView>>>(
                new GetCookbookActivity(sam, cookbook.Id)
            )
        ).Value;
        await Assert
            .That(activity.Select(e => e.Entry.Kind))
            .IsEquivalentTo([CookbookActivityKind.Added]);
    }
}
