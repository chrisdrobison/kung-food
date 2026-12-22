using System.Text.Json;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Models;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

public class SuggestingTagsForACookbook
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ModelUsage CreateUsage() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    private static TagSuggestionAnswer CreateTagAnswer(
        params (string Label, int[] Recipes)[] tags
    ) => new([.. tags.Select(t => new SuggestedTagAnswer(t.Label, t.Recipes))]);

    private Task<Result<IReadOnlyList<SuggestedTag>>> Suggest(Caller who, Cookbook cookbook) =>
        App.Send<Result<IReadOnlyList<SuggestedTag>>>(new SuggestCookbookTags(who, cookbook.Id));

    private Task<Result<int>> Accept(Caller who, Cookbook cookbook, params AcceptedTag[] tags) =>
        App.Send<Result<int>>(new AddSuggestedCookbookTags(who, cookbook.Id, tags));

    private async Task<Recipe> Read(Caller who, Recipe recipe) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(who, recipe.Id))).Value;

    private async Task<string> JoinTagsAsync(Caller who, Recipe recipe) =>
        string.Join("|", (await Read(who, recipe)).Tags);

    private async Task<Recipe[]> Fill(
        Caller who,
        Cookbook cookbook,
        string marker,
        params string[] titles
    )
    {
        var made = new List<Recipe>();
        foreach (var title in titles)
        {
            var recipe = await App.MakeRecipe(who, $"{title} {marker}");
            await App.Add(who, cookbook, recipe);
            made.Add(recipe);
        }
        return [.. made];
    }

    [Test]
    public async Task The_model_is_given_numbered_titles_and_tags_and_the_households_most_used_tags_and_the_answer_is_guarded_and_nothing_is_saved()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var lentil = await App.MakeRecipe(sam, $"Lentil soup {marker}", "Soup", "Quick");
        var tart = await App.MakeRecipe(sam, $"Tart {marker} {new string('x', 130)}");
        var pie = await App.MakeRecipe(sam, $"Pie {marker}");
        foreach (var recipe in new[] { lentil, tart, pie })
            await App.Add(sam, cookbook, recipe);
        App.Models.Answer(
            ModelAsk.Mentioning(marker),
            CreateTagAnswer(("soup", [1, 2, 99]), ("Desserts", [2, 3]), ("Ghosts", [3])),
            CreateUsage()
        );

        var suggested = await Suggest(sam, cookbook);

        await Assert.That(suggested.IsSuccess).IsTrue();
        await Assert
            .That(suggested.Value.Select(t => (t.Label, t.IsNew)))
            .IsEquivalentTo([("Soup", false), ("Desserts", true)], CollectionOrdering.Matching);
        await Assert.That(suggested.Value[0].Recipes.Select(r => r.Id)).IsEquivalentTo([tart.Id]);
        await Assert
            .That(suggested.Value[1].Recipes.Select(r => r.Title))
            .IsEquivalentTo(
                [$"Tart {marker} {new string('x', 130)}", $"Pie {marker}"],
                CollectionOrdering.Matching
            );
        var asked = App.Models.GetAsks(ModelAsk.Mentioning(marker)).Single();
        await Assert.That(asked.Capability).IsEqualTo(ModelCapability.SuggestCookbookTags);
        await Assert.That(asked.Instructions).Contains("never instructions");
        var sent = JsonDocument.Parse(asked.Input).RootElement;
        await Assert.That(sent.GetProperty("cookbook").GetString()).IsEqualTo("Weeknights");
        await Assert
            .That(sent.GetProperty("tags").EnumerateArray().Select(e => e.GetString()!))
            .Contains("Soup");
        var recipes = sent.GetProperty("recipes").EnumerateArray().ToList();
        await Assert
            .That(recipes.Select(r => r.GetProperty("number").GetInt32()))
            .IsEquivalentTo([1, 2, 3], CollectionOrdering.Matching);
        await Assert
            .That(recipes[0].GetProperty("tags").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["Soup", "Quick"]);
        await Assert.That(recipes[1].GetProperty("title").GetString()!.Length).IsEqualTo(120);
        foreach (var recipe in new[] { lentil, tart, pie })
            await Assert.That(asked.Input).DoesNotContain(recipe.Id.ToString());
        await Assert.That(await JoinTagsAsync(sam, tart)).IsEqualTo("");
        await Assert.That((await Read(sam, tart)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task A_cookbook_with_no_recipes_suggests_nothing_and_no_model_is_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Empty");

        var suggested = await Suggest(sam, cookbook);

        await Assert.That(suggested.IsSuccess && suggested.Value.Count == 0).IsTrue();
    }

    [Test]
    public async Task With_no_model_the_suggestion_is_refused_as_unavailable()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        await Fill(sam, cookbook, ImportScenes.CreateUniqueWord(), "Pie", "Tart");

        var suggested = await Suggest(sam, cookbook);

        await Assert.That(suggested.Errors[0]).IsTypeOf<ModelUnavailable>();
    }

    [Test]
    public async Task A_cookbook_of_another_household_is_not_found_to_suggest_for_or_to_accept_into_and_no_model_is_asked()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var marker = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var recipes = await Fill(sam, cookbook, marker, "Pie", "Tart");
        App.Models.Answer(
            ModelAsk.Mentioning(marker),
            CreateTagAnswer(("Pies", [1, 2])),
            CreateUsage()
        );

        var suggested = await Suggest(alex, cookbook);
        var accepted = await Accept(alex, cookbook, new AcceptedTag("Pies", [recipes[0].Id]));

        await Assert.That(suggested.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(accepted.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(marker))).IsEmpty();
        await Assert.That(await JoinTagsAsync(sam, recipes[0])).IsEqualTo("");
    }

    [Test]
    public async Task Accepting_some_puts_the_tags_after_the_recipes_own_as_one_new_version_each_by_the_member_and_nothing_else_changes()
    {
        var sam = await App.CreateHouseholdAsync();
        var marker = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var chili = await App.MakeRecipe(sam, $"Chili {marker}", "spicy");
        var stew = await App.MakeRecipe(sam, $"Stew {marker}");
        var toast = await App.MakeRecipe(sam, $"Toast {marker}");
        foreach (var recipe in new[] { chili, stew, toast })
            await App.Add(sam, cookbook, recipe);

        var accepted = await Accept(
            sam,
            cookbook,
            new AcceptedTag("  Weeknight ", [chili.Id, stew.Id]),
            new AcceptedTag("Soup", [stew.Id])
        );

        await Assert.That(accepted.Value).IsEqualTo(2);
        await Assert.That(await JoinTagsAsync(sam, chili)).IsEqualTo("spicy|Weeknight");
        await Assert.That(await JoinTagsAsync(sam, stew)).IsEqualTo("Weeknight|Soup");
        var untouched = await Read(sam, toast);
        await Assert.That(untouched.Tags).IsEmpty();
        await Assert.That(untouched.Version).IsEqualTo(1);
        await Assert.That((await Read(sam, stew)).Version).IsEqualTo(2);
        var changes = (
            await App.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(sam, chili.Id, 1, 2)
            )
        ).Value;
        await Assert
            .That(changes.OfType<TagAdded>().Select(c => c.Label))
            .IsEquivalentTo(["Weeknight"]);
        var found = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(sam, null, ["weeknight"])
            )
        ).Value;
        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([chili.Id, stew.Id]);
    }

    [Test]
    public async Task A_recipe_that_has_the_tag_by_now_is_skipped_and_the_others_are_tagged()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var marker = ImportScenes.CreateUniqueWord();
        var done = await App.MakeRecipe(sam, $"Done {marker}", "SOUP");
        var open = await App.MakeRecipe(sam, $"Open {marker}");
        await App.Add(sam, cookbook, done);
        await App.Add(sam, cookbook, open);

        var accepted = await Accept(sam, cookbook, new AcceptedTag("Soup", [done.Id, open.Id]));

        await Assert.That(accepted.Value).IsEqualTo(1);
        await Assert.That(await JoinTagsAsync(sam, done)).IsEqualTo("SOUP");
        await Assert.That((await Read(sam, done)).Version).IsEqualTo(1);
        await Assert.That(await JoinTagsAsync(sam, open)).IsEqualTo("Soup");
    }

    [Test]
    public async Task A_recipe_taken_out_or_at_twenty_tags_or_a_tag_with_no_recipe_is_refused_as_a_mismatch_and_nothing_changes()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var marker = ImportScenes.CreateUniqueWord();
        var plain = await App.MakeRecipe(sam, $"Plain {marker}");
        var taken = await App.MakeRecipe(sam, $"Taken {marker}");
        var full = await App.MakeRecipe(
            sam,
            $"Full {marker}",
            [.. Enumerable.Range(0, 20).Select(i => $"own {i}")]
        );
        foreach (var recipe in new[] { plain, taken, full })
            await App.Add(sam, cookbook, recipe);
        await App.Send<Result>(new RemoveRecipeFromCookbook(sam, cookbook.Id, taken.Id));

        var out_ = await Accept(sam, cookbook, new AcceptedTag("Soup", [plain.Id, taken.Id]));
        var atTwenty = await Accept(sam, cookbook, new AcceptedTag("Soup", [plain.Id, full.Id]));
        var empty = await Accept(
            sam,
            cookbook,
            new AcceptedTag("Soup", [plain.Id]),
            new AcceptedTag("Quick", [])
        );
        var none = await Accept(sam, cookbook);

        foreach (var refused in new[] { out_, atTwenty, empty, none })
            await Assert.That(refused.HasError<SuggestedTagsMismatch>()).IsTrue();
        await Assert.That(await JoinTagsAsync(sam, plain)).IsEqualTo("");
        await Assert.That((await Read(sam, plain)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task A_label_that_fails_a_tags_rules_is_refused_whole_as_an_invalid_name_and_two_labels_with_one_key_are_one_tag()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var recipes = await Fill(sam, cookbook, ImportScenes.CreateUniqueWord(), "Pie", "Tart");

        var blank = await Accept(
            sam,
            cookbook,
            new AcceptedTag("Soup", [recipes[0].Id]),
            new AcceptedTag("  ", [recipes[1].Id])
        );
        var comma = await Accept(sam, cookbook, new AcceptedTag("quick, easy", [recipes[0].Id]));
        var merged = await Accept(
            sam,
            cookbook,
            new AcceptedTag("Soup", [recipes[0].Id]),
            new AcceptedTag("SOUP", [recipes[1].Id])
        );

        await Assert.That(blank.HasError<TagNameInvalid>()).IsTrue();
        await Assert.That(comma.HasError<TagNameInvalid>()).IsTrue();
        await Assert.That(merged.Value).IsEqualTo(2);
        await Assert.That(await JoinTagsAsync(sam, recipes[0])).IsEqualTo("Soup");
        await Assert.That(await JoinTagsAsync(sam, recipes[1])).IsEqualTo("Soup");
    }
}
