using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class TaggingRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<Recipe>> Create(Caller who, string title, params string[] tags) =>
        App.Send<Result<Recipe>>(
            new CreateRecipe(who, title, [], [], Facts: new RecipeFactsInput(Tags: tags))
        );

    private Task<Result<Recipe>> Change(Caller who, Recipe current, params string[]? tags) =>
        App.Send<Result<Recipe>>(
            new UpdateRecipe(
                who,
                current.Id,
                current.Version,
                current.Title,
                [],
                [],
                tags is null ? null : new RecipeFactsInput(Tags: tags)
            )
        );

    private async Task<IReadOnlyList<RecipeListing>> ListRecipesAsync(
        Caller who,
        string? search = null,
        params string[] tags
    ) =>
        (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who, search, tags))
        ).Value;

    private async Task<IReadOnlyList<RecipeTagCount>> ListTagsAsync(Caller who) =>
        await App.Send<IReadOnlyList<RecipeTagCount>>(new ListRecipeTags(who));

    private string JoinTitles(IEnumerable<RecipeListing> listed) =>
        string.Join(", ", listed.Select(r => r.Title));

    [Test]
    public async Task A_refused_update_leaves_the_stored_tags_alone()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = (await Create(sam, "Chili", "weeknight")).Value;

        var refused = await Change(sam, made, "a", "A");

        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, made.Id))).Value;
        await Assert.That(refused.IsFailed).IsTrue();
        await Assert.That(read.Version).IsEqualTo(1);
        await Assert.That(string.Join("|", read.Tags)).IsEqualTo("weeknight");
    }

    [Test]
    public async Task An_update_replaces_the_tags_and_one_that_leaves_them_out_removes_them()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = (await Create(sam, "Chili", "weeknight", "spicy")).Value;

        var changed = (await Change(sam, made, "spicy", "freezes well")).Value;
        var cleared = (await Change(sam, changed, tags: null)).Value;

        await Assert.That(string.Join("|", changed.Tags)).IsEqualTo("spicy|freezes well");
        await Assert.That(cleared.Tags).IsEmpty();
    }

    [Test]
    public async Task History_names_the_tags_added_and_removed()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = (await Create(sam, "Chili", "weeknight", "spicy")).Value;
        await Change(sam, made, "spicy", "freezes well");

        var changes = (
            await App.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(sam, made.Id, 1, 2)
            )
        ).Value;

        await Assert
            .That(changes.OfType<TagAdded>().Select(c => c.Label))
            .IsEquivalentTo(["freezes well"]);
        await Assert
            .That(changes.OfType<TagRemoved>().Select(c => c.Label))
            .IsEquivalentTo(["weeknight"]);
        await Assert.That(changes.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments("long", "tags[1]", TagProblem.TooLong)]
    [Arguments("many", "tags", TagProblem.TooMany)]
    [Arguments("comma", "tags[0]", TagProblem.HasComma)]
    [Arguments("control", "tags[2]", TagProblem.HasControlCharacter)]
    [Arguments("duplicate", "tags[1]", TagProblem.Duplicate)]
    public async Task A_tag_fault_is_refused_naming_the_field_and_the_problem_and_saves_nothing(
        string kind,
        string field,
        TagProblem problem
    )
    {
        var sam = await App.CreateHouseholdAsync();
        string[] tags = kind switch
        {
            "long" => ["fine", new string('t', 41)],
            "many" => [.. Enumerable.Range(0, 21).Select(i => $"tag {i}")],
            "comma" => ["quick, easy"],
            "control" => ["a", "b", "bad\u0007bell"],
            _ => ["Crème", "creme"],
        };

        var refused = await Create(sam, "Chili", tags);

        var refusal = (RecipeTagInvalid)refused.Errors.Single();
        await Assert.That(refusal.Field).IsEqualTo(field);
        await Assert.That(refusal.Problem).IsEqualTo(problem);
        await Assert.That(await ListRecipesAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task Filtering_by_more_than_ten_tags_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();

        var refused = await App.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam, null, [.. Enumerable.Range(0, 11).Select(i => $"t{i}")])
        );
        var edge = await App.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam, null, [.. Enumerable.Range(0, 10).Select(i => $"t{i}")])
        );
        var repeated = await App.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam, null, [.. Enumerable.Repeat("t", 12)])
        );

        await Assert.That(refused.HasError<TooManyTagFilters>()).IsTrue();
        await Assert.That(edge.IsSuccess).IsTrue();
        await Assert.That(repeated.IsSuccess).IsTrue();
    }
}
