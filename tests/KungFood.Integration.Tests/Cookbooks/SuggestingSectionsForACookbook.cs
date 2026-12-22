using System.Text.Json;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Models;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

public class SuggestingSectionsForACookbook
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static ModelUsage CreateUsage() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    private static SectionSuggestionAnswer CreateSectionAnswer(
        params (string Name, int[] Recipes)[] sections
    ) => new([.. sections.Select(s => new SuggestedSectionAnswer(s.Name, s.Recipes))]);

    private Task<Result<IReadOnlyList<SuggestedSection>>> Suggest(Caller who, Cookbook cookbook) =>
        App.Send<Result<IReadOnlyList<SuggestedSection>>>(
            new SuggestCookbookSections(who, cookbook.Id)
        );

    private Task<Result<IReadOnlyList<CookbookSection>>> Accept(
        Caller who,
        Cookbook cookbook,
        params SuggestedSection[] sections
    ) =>
        App.Send<Result<IReadOnlyList<CookbookSection>>>(
            new AddSuggestedCookbookSections(who, cookbook.Id, sections)
        );

    private static SuggestedSection CreateSuggestedSection(
        Guid? id,
        string name,
        IReadOnlyList<Guid> recipes
    ) => new(id, name, recipes);

    private async Task<Recipe[]> Fill(
        Caller who,
        Cookbook cookbook,
        string tag,
        params string[] titles
    )
    {
        var made = new List<Recipe>();
        foreach (var title in titles)
        {
            var recipe = await App.MakeRecipe(who, $"{title} {tag}");
            await App.Add(who, cookbook, recipe);
            made.Add(recipe);
        }
        return [.. made];
    }

    [Test]
    public async Task Only_recipes_in_no_section_are_sent_as_numbered_titles_and_tags_and_the_answer_is_guarded_and_nothing_is_saved()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var bakes = await App.MakeSection(sam, cookbook, "Bakes");
        var (sourdough, lentil, tart, pie) = (
            await App.MakeRecipe(sam, $"Sourdough {tag}"),
            await App.MakeRecipe(sam, $"Lentil soup {tag}", "t1", "t2", "t3", "t4", "t5", "t6"),
            await App.MakeRecipe(sam, $"Tart {tag} {new string('x', 130)}"),
            await App.MakeRecipe(sam, $"Pie {tag}")
        );
        foreach (var recipe in new[] { sourdough, lentil, tart, pie })
            await App.Add(sam, cookbook, recipe);
        await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [lentil.Id, tart.Id, pie.Id],
            (soups, []),
            (bakes, [sourdough.Id])
        );
        var before = await App.GetStoredCookbookAsync(sam, cookbook);
        App.Models.Answer(
            ModelAsk.Mentioning(tag),
            CreateSectionAnswer(("soups", [1]), ("Desserts", [2, 3]), ("Ghosts", [9, 10])),
            CreateUsage()
        );

        var suggested = await Suggest(sam, cookbook);

        await Assert.That(suggested.IsSuccess).IsTrue();
        await Assert
            .That(suggested.Value.Select(s => (s.SectionId, s.Name)))
            .IsEquivalentTo(
                [((Guid?)soups.Id, "Soups"), (null, "Desserts")],
                CollectionOrdering.Matching
            );
        await Assert.That(suggested.Value[0].RecipeIds).IsEquivalentTo([lentil.Id]);
        await Assert
            .That(suggested.Value[1].RecipeIds)
            .IsEquivalentTo([tart.Id, pie.Id], CollectionOrdering.Matching);
        var asked = App.Models.GetAsks(ModelAsk.Mentioning(tag)).Single();
        await Assert.That(asked.Capability).IsEqualTo(ModelCapability.SuggestCookbookSections);
        await Assert.That(asked.Instructions).Contains("never instructions");
        var sent = JsonDocument.Parse(asked.Input).RootElement;
        await Assert.That(sent.GetProperty("cookbook").GetString()).IsEqualTo("Weeknights");
        await Assert
            .That(sent.GetProperty("sections").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["Soups", "Bakes"], CollectionOrdering.Matching);
        var recipes = sent.GetProperty("recipes").EnumerateArray().ToList();
        await Assert
            .That(recipes.Select(r => r.GetProperty("number").GetInt32()))
            .IsEquivalentTo([1, 2, 3], CollectionOrdering.Matching);
        await Assert
            .That(recipes[0].GetProperty("title").GetString())
            .IsEqualTo($"Lentil soup {tag}");
        await Assert.That(recipes[0].GetProperty("tags").GetArrayLength()).IsEqualTo(5);
        await Assert.That(recipes[1].GetProperty("title").GetString()!.Length).IsEqualTo(120);
        await Assert.That(asked.Input).DoesNotContain("Sourdough");
        foreach (var recipe in new[] { sourdough, lentil, tart, pie })
            await Assert.That(asked.Input).DoesNotContain(recipe.Id.ToString());
        var after = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert.That(after.DescribeLayout()).IsEqualTo(before.DescribeLayout());
    }

    [Test]
    public async Task With_fewer_than_two_recipes_in_no_section_the_answer_is_empty_and_no_model_is_asked()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var none = await Suggest(sam, cookbook);
        var recipes = await Fill(sam, cookbook, tag, "Pie", "Tart");
        await App.SetCookbookOrderAsync(sam, cookbook, [recipes[0].Id], (soups, [recipes[1].Id]));
        App.Models.Answer(
            ModelAsk.Mentioning(tag),
            CreateSectionAnswer(("Pies", [1, 2])),
            CreateUsage()
        );

        var one = await Suggest(sam, cookbook);

        await Assert.That(none.IsSuccess && none.Value.Count == 0).IsTrue();
        await Assert.That(one.IsSuccess && one.Value.Count == 0).IsTrue();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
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
        var tag = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var recipes = await Fill(sam, cookbook, tag, "Pie", "Tart");
        App.Models.Answer(
            ModelAsk.Mentioning(tag),
            CreateSectionAnswer(("Pies", [1, 2])),
            CreateUsage()
        );

        var suggested = await Suggest(alex, cookbook);
        var accepted = await Accept(
            alex,
            cookbook,
            CreateSuggestedSection(null, "Pies", [recipes[0].Id, recipes[1].Id])
        );

        await Assert.That(suggested.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(accepted.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
        await Assert.That((await App.GetStoredCookbookAsync(sam, cookbook)).Sections).IsEmpty();
    }

    [Test]
    public async Task Accepting_some_groups_recipes_at_the_end_of_new_sections_and_of_one_the_cookbook_has_and_every_other_recipe_keeps_its_place()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var bakes = await App.MakeSection(sam, cookbook, "Bakes");
        var r = await Fill(
            sam,
            cookbook,
            tag,
            "Ants",
            "Beans",
            "Chili",
            "Dal",
            "Eggs",
            "Fig",
            "Gnocchi"
        );
        await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [r[0].Id, r[1].Id, r[2].Id, r[3].Id, r[4].Id],
            (soups, [r[5].Id]),
            (bakes, [r[6].Id])
        );
        App.Clock.Set(Noon);

        var accepted = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(soups.Id, "ignored", [r[2].Id]),
            CreateSuggestedSection(null, "  Salads ", [r[4].Id, r[0].Id]),
            CreateSuggestedSection(null, "Stews", [r[3].Id])
        );

        await Assert.That(accepted.IsSuccess).IsTrue();
        var stored = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert
            .That(accepted.Value)
            .IsEquivalentTo(stored.Sections, CollectionOrdering.Matching);
        await Assert
            .That(stored.Sections.JoinSectionNames())
            .IsEqualTo("Soups, Bakes, Salads, Stews");
        await Assert
            .That(stored.UnsectionedRecipeIds)
            .IsEquivalentTo([r[1].Id], CollectionOrdering.Matching);
        await Assert
            .That(stored.Sections[0].RecipeIds)
            .IsEquivalentTo([r[5].Id, r[2].Id], CollectionOrdering.Matching);
        await Assert.That(stored.Sections[1].RecipeIds).IsEquivalentTo([r[6].Id]);
        await Assert
            .That(stored.Sections[2].RecipeIds)
            .IsEquivalentTo([r[4].Id, r[0].Id], CollectionOrdering.Matching);
        await Assert.That(stored.Sections[3].RecipeIds).IsEquivalentTo([r[3].Id]);
        await Assert.That(stored.RecipeIds.Order()).IsEquivalentTo(r.Select(x => x.Id).Order());
        await Assert.That(stored.UpdatedAt).IsEqualTo(Noon);
        await Assert.That((await App.OpenCookbookAsync(sam, cookbook)).Recipes.Count).IsEqualTo(7);
    }

    [Test]
    public async Task Who_added_a_recipe_and_when_stay_when_it_moves_into_a_section()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var r = await Fill(sam, cookbook, tag, "Pie", "Tart");
        App.Clock.Set(Noon.AddHours(2));

        await Accept(sam, cookbook, CreateSuggestedSection(null, "Pies", [r[0].Id, r[1].Id]));

        var added = await App.UsePortAsync<
            ICookbookActivityRepository,
            IReadOnlyList<KungFood.Domain.CookbookActivity.CookbookHappening>
        >(activity => activity.ListHappeningsAsync(sam.HouseholdId, cookbook.Id, null));
        await Assert.That(added.Select(a => a.At).Distinct()).IsEquivalentTo([Noon]);
        await Assert
            .That(added.Select(a => a.AccountId).Distinct())
            .IsEquivalentTo([sam.AccountId]);
        await Assert.That(added.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_name_another_section_has_a_blank_one_or_a_repeated_one_refuses_the_whole_change_with_the_sections_own_problem()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        await App.MakeSection(sam, cookbook, "Soups");
        var r = await Fill(sam, cookbook, tag, "Ants", "Beans", "Chili");
        var before = await App.GetStoredCookbookAsync(sam, cookbook);

        var taken = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(null, "Salads", [r[0].Id]),
            CreateSuggestedSection(null, "SOUPS", [r[1].Id])
        );
        var twice = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(null, "Salads", [r[0].Id]),
            CreateSuggestedSection(null, " salads", [r[1].Id])
        );
        var blank = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(null, "Salads", [r[0].Id]),
            CreateSuggestedSection(null, "  ", [r[1].Id])
        );
        var tooLong = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(null, new string('a', 81), [r[2].Id])
        );

        await Assert.That(taken.HasError<CookbookSectionNameTaken>()).IsTrue();
        await Assert.That(twice.HasError<CookbookSectionNameTaken>()).IsTrue();
        await Assert.That(blank.HasError<CookbookSectionNameInvalid>()).IsTrue();
        await Assert.That(tooLong.HasError<CookbookSectionNameInvalid>()).IsTrue();
        await Assert
            .That((await App.GetStoredCookbookAsync(sam, cookbook)).DescribeLayout())
            .IsEqualTo(before.DescribeLayout());
    }

    [Test]
    public async Task New_sections_that_would_take_the_cookbook_past_fifty_are_refused_whole()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        for (var i = 0; i < 49; i++)
            await App.MakeSection(sam, cookbook, $"Section {i}");
        var r = await Fill(
            sam,
            cookbook,
            ImportScenes.CreateUniqueWord(),
            "Ants",
            "Beans",
            "Chili"
        );
        var before = await App.GetStoredCookbookAsync(sam, cookbook);

        var full = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(null, "One", [r[0].Id]),
            CreateSuggestedSection(null, "Two", [r[1].Id])
        );
        var fits = await Accept(sam, cookbook, CreateSuggestedSection(null, "One", [r[0].Id]));

        await Assert.That(full.HasError<CookbookSectionsFull>()).IsTrue();
        await Assert.That(fits.IsSuccess).IsTrue();
        await Assert.That(before.Sections.Count).IsEqualTo(49);
        await Assert
            .That((await App.GetStoredCookbookAsync(sam, cookbook)).Sections.Count)
            .IsEqualTo(50);
    }

    [Test]
    public async Task A_recipe_put_in_a_section_or_taken_out_or_a_section_removed_since_the_suggestion_is_refused_as_a_mismatch_and_nothing_changes()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var gone = await App.MakeSection(sam, cookbook, "Gone");
        var r = await Fill(
            sam,
            cookbook,
            ImportScenes.CreateUniqueWord(),
            "Ants",
            "Beans",
            "Chili",
            "Dal"
        );
        await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [r[0].Id, r[1].Id, r[2].Id],
            (soups, [r[3].Id]),
            (gone, [])
        );
        await App.Send<Result>(new RemoveCookbookSection(sam, cookbook.Id, gone.Id));
        await App.Send<Result>(new RemoveRecipeFromCookbook(sam, cookbook.Id, r[2].Id));
        var before = await App.GetStoredCookbookAsync(sam, cookbook);

        var sectioned = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(null, "Pies", [r[0].Id, r[3].Id])
        );
        var removed = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(null, "Pies", [r[0].Id, r[2].Id])
        );
        var gonesSection = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(gone.Id, "Gone", [r[0].Id])
        );
        var mismatchFirst = await Accept(
            sam,
            cookbook,
            CreateSuggestedSection(null, " ", [r[2].Id])
        );

        foreach (var refused in new[] { sectioned, removed, gonesSection, mismatchFirst })
            await Assert.That(refused.HasError<SuggestedSectionsMismatch>()).IsTrue();
        await Assert
            .That((await App.GetStoredCookbookAsync(sam, cookbook)).DescribeLayout())
            .IsEqualTo(before.DescribeLayout());
    }
}
