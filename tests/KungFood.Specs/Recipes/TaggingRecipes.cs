using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Recipes;

public class TaggingRecipes
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await AccountsAndHouseholds.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static Task<Result<Recipe>> Create(
        SpecSystem system,
        SignedUpAccount who,
        string title,
        params string[] tags
    ) =>
        system.Send<Result<Recipe>>(
            new CreateRecipe(who.Caller, title, [], [], Facts: new RecipeFactsDraft(Tags: tags))
        );

    private static Task<Result<Recipe>> Change(
        SpecSystem system,
        SignedUpAccount who,
        Recipe current,
        params string[]? tags
    ) =>
        system.Send<Result<Recipe>>(
            new UpdateRecipe(
                who.Caller,
                current.Id,
                current.Version,
                current.Title,
                [],
                [],
                tags is null ? null : new RecipeFactsDraft(Tags: tags)
            )
        );

    private static async Task<IReadOnlyList<RecipeListing>> Listed(
        SpecSystem system,
        SignedUpAccount who,
        string? search = null,
        params string[] tags
    ) =>
        (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(who.Caller, search, tags)
            )
        ).Value;

    private static async Task<IReadOnlyList<RecipeTagCount>> Tags(
        SpecSystem system,
        SignedUpAccount who
    ) => await system.Send<IReadOnlyList<RecipeTagCount>>(new ListRecipeTags(who.Caller));

    private static string Titles(IEnumerable<RecipeListing> listed) =>
        string.Join(", ", listed.Select(r => r.Title));

    [Test]
    public async Task Tags_are_kept_as_typed_with_their_whitespace_tidied_and_read_back_in_order()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var made = await Create(system, sam, "Chili", "  Weeknight ", "freezes   well", "", "  ");

        var read = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Value.Id))
        ).Value;
        await Assert.That(string.Join("|", read.Tags)).IsEqualTo("Weeknight|freezes well");
        await Assert.That((await Listed(system, sam))[0].Tags).IsEquivalentTo(read.Tags);
    }

    [Test]
    public async Task A_recipe_made_without_tags_has_none()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var made = await system.Send<Result<Recipe>>(new CreateRecipe(sam.Caller, "Chili", [], []));

        await Assert.That(made.Value.Tags).IsEmpty();
    }

    [Test]
    public async Task The_key_ignores_case_accents_and_extra_whitespace_and_nothing_else()
    {
        await Assert.That(TagKey.Of("Vegetarian")).IsEqualTo(TagKey.Of("vegetarian"));
        await Assert.That(TagKey.Of("  Crème   Brûlée ")).IsEqualTo("creme brulee");
        await Assert.That(TagKey.Of("Café")).IsEqualTo(TagKey.Of("CAFE"));
        await Assert.That(TagKey.Of("one pot")).IsNotEqualTo(TagKey.Of("onepot"));
    }

    [Test]
    public async Task A_tag_of_forty_characters_is_the_longest_and_one_over_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var edge = await Create(system, sam, "Chili", new string('t', 40));
        var over = await Create(system, sam, "Chili", "fine", new string('t', 41));

        await Assert.That(edge.IsSuccess).IsTrue();
        var refusal = (RecipeTagInvalid)over.Errors.Single();
        await Assert.That(refusal.Field).IsEqualTo("tags[1]");
        await Assert.That(refusal.Problem).IsEqualTo(TagProblem.TooLong);
    }

    [Test]
    public async Task More_than_twenty_tags_are_refused_and_empty_ones_do_not_count()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var twenty = Enumerable.Range(0, 20).Select(i => $"tag {i}");

        var edge = await Create(system, sam, "Chili", [.. twenty, "", " "]);
        var over = await Create(system, sam, "Chili", [.. twenty, "tag 20"]);

        await Assert.That(edge.IsSuccess).IsTrue();
        var refusal = (RecipeTagInvalid)over.Errors.Single();
        await Assert.That(refusal.Field).IsEqualTo("tags");
        await Assert.That(refusal.Problem).IsEqualTo(TagProblem.TooMany);
    }

    [Test]
    public async Task A_tag_with_a_comma_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var made = await Create(system, sam, "Chili", "quick, easy");

        var refusal = (RecipeTagInvalid)made.Errors.Single();
        await Assert.That(refusal.Field).IsEqualTo("tags[0]");
        await Assert.That(refusal.Problem).IsEqualTo(TagProblem.HasComma);
    }

    [Test]
    public async Task A_tag_with_a_control_character_is_refused_but_a_line_break_is_only_whitespace()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var control = await Create(system, sam, "Chili", "bad\u0007bell");
        var broken = await Create(system, sam, "Chili", "one\npot");

        var refusal = (RecipeTagInvalid)control.Errors.Single();
        await Assert.That(refusal.Problem).IsEqualTo(TagProblem.HasControlCharacter);
        await Assert.That(broken.Value.Tags[0]).IsEqualTo("one pot");
    }

    [Test]
    public async Task Two_tags_that_differ_only_in_case_or_accents_are_a_duplicate()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var made = await Create(system, sam, "Chili", "Vegetarian", "easy", "vegetarian");
        var accents = await Create(system, sam, "Chili", "Crème", "creme");

        var refusal = (RecipeTagInvalid)made.Errors.Single();
        await Assert.That(refusal.Field).IsEqualTo("tags[2]");
        await Assert.That(refusal.Problem).IsEqualTo(TagProblem.Duplicate);
        await Assert.That(accents.Errors.Single()).IsTypeOf<RecipeTagInvalid>();
    }

    [Test]
    public async Task A_refused_update_leaves_the_stored_tags_alone()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = (await Create(system, sam, "Chili", "weeknight")).Value;

        var refused = await Change(system, sam, made, "a", "A");

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, made.Id))).Value;
        await Assert.That(refused.IsFailed).IsTrue();
        await Assert.That(read.Version).IsEqualTo(1);
        await Assert.That(string.Join("|", read.Tags)).IsEqualTo("weeknight");
    }

    [Test]
    public async Task An_update_replaces_the_tags_and_one_that_leaves_them_out_removes_them()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = (await Create(system, sam, "Chili", "weeknight", "spicy")).Value;

        var changed = (await Change(system, sam, made, "spicy", "freezes well")).Value;
        var cleared = (await Change(system, sam, changed, tags: null)).Value;

        await Assert.That(string.Join("|", changed.Tags)).IsEqualTo("spicy|freezes well");
        await Assert.That(cleared.Tags).IsEmpty();
    }

    [Test]
    public async Task History_names_the_tags_added_and_removed()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = (await Create(system, sam, "Chili", "weeknight", "spicy")).Value;
        await Change(system, sam, made, "spicy", "freezes well");

        var changes = (
            await system.Send<Result<IReadOnlyList<RecipeChange>>>(
                new CompareRecipeVersions(sam.Caller, made.Id, 1, 2)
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
    public async Task Restoring_an_earlier_version_brings_its_tags_back()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var first = (await Create(system, sam, "Chili", "weeknight")).Value;
        var second = (await Change(system, sam, first, tags: null)).Value;

        var restored = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, first.Id, 1, second.Version)
        );

        await Assert.That(restored.IsSuccess).IsTrue();
        await Assert.That(string.Join("|", restored.Value.Tags)).IsEqualTo("weeknight");
        await Assert.That(restored.Value.Version).IsEqualTo(3);
    }

    [Test]
    public async Task The_household_s_tags_are_counted_once_per_key_with_the_newest_recipe_s_spelling()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var clock = system.Fake<FakeClock>();
        await Create(system, sam, "Old", "vegetarian", "Weeknight");
        clock.Advance(TimeSpan.FromMinutes(1));
        await Create(system, sam, "Middle", "Vegetarian", "freezes well");
        clock.Advance(TimeSpan.FromMinutes(1));
        await Create(system, sam, "New", "VEGETARIAN");

        var tags = await Tags(system, sam);

        await Assert
            .That(string.Join(", ", tags.Select(t => $"{t.Label} {t.Count}")))
            .IsEqualTo("VEGETARIAN 3, freezes well 1, Weeknight 1");
    }

    [Test]
    public async Task A_household_with_no_tags_has_an_empty_list()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Create(system, sam, "Chili");

        await Assert.That(await Tags(system, sam)).IsEmpty();
    }

    [Test]
    public async Task Filtering_by_a_tag_lists_only_the_recipes_that_have_it_ignoring_case_and_accents()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Create(system, sam, "Chili", "Weeknight", "spicy");
        await Create(system, sam, "Crème", "Dessert");
        await Create(system, sam, "Dessert pie", "Crème");
        await Create(system, sam, "Plain");

        await Assert.That(Titles(await Listed(system, sam, null, "weeknight"))).IsEqualTo("Chili");
        await Assert
            .That(Titles(await Listed(system, sam, null, "CREME")))
            .IsEqualTo("Dessert pie");
        await Assert.That(await Listed(system, sam, null, "nothing")).IsEmpty();
        await Assert.That((await Listed(system, sam)).Count).IsEqualTo(4);
    }

    [Test]
    public async Task Filtering_by_two_tags_needs_both()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Create(system, sam, "Chili", "weeknight", "vegetarian");
        await Create(system, sam, "Stew", "weeknight");
        await Create(system, sam, "Salad", "vegetarian");

        var both = await Listed(system, sam, null, "weeknight", "Vegetarian");

        await Assert.That(Titles(both)).IsEqualTo("Chili");
        await Assert.That(string.Join("|", both[0].Tags ?? [])).IsEqualTo("weeknight|vegetarian");
    }

    [Test]
    public async Task Filtering_by_more_than_ten_tags_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var refused = await system.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam.Caller, null, [.. Enumerable.Range(0, 11).Select(i => $"t{i}")])
        );
        var edge = await system.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam.Caller, null, [.. Enumerable.Range(0, 10).Select(i => $"t{i}")])
        );
        var repeated = await system.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam.Caller, null, [.. Enumerable.Repeat("t", 12)])
        );

        await Assert.That(refused.HasError<TooManyTagFilters>()).IsTrue();
        await Assert.That(edge.IsSuccess).IsTrue();
        await Assert.That(repeated.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_search_finds_a_tag_and_names_it()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var soup = (await Create(system, sam, "Barley Soup", "freezes well")).Value;
        await Create(system, sam, "Pancakes", "breakfast");

        var found = await Listed(system, sam, "freezes");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([soup.Id]);
        await Assert
            .That(found[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Tag, "freezes well"));
    }

    [Test]
    public async Task A_title_match_outranks_a_tag_match_which_outranks_an_ingredient_match()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await system.Send<Result<Recipe>>(
            new CreateRecipe(
                sam.Caller,
                "Soup",
                [
                    new IngredientGroupDraft(
                        null,
                        [new("1 cup lentils", null, null, null, null, null)]
                    ),
                ],
                [],
                Facts: new RecipeFactsDraft(Tags: ["lentils"])
            )
        );

        var found = await Listed(system, sam, "lentils");

        await Assert.That(found[0].Match!.Kind).IsEqualTo(RecipeMatchKind.Tag);
    }

    [Test]
    public async Task A_filter_with_a_search_searches_within_the_filtered_recipes()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var chili = (await Create(system, sam, "Lentil Chili", "weeknight")).Value;
        await Create(system, sam, "Lentil Stew", "weekend");
        await Create(system, sam, "Weeknight Pasta", "weeknight");

        var found = await Listed(system, sam, "lentil", "weeknight");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([chili.Id]);
    }

    [Test]
    public async Task Another_household_s_recipes_tags_and_matches_never_appear()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await Create(system, alex, "Alex's Chili", "weeknight", "secret");
        var mine = (await Create(system, sam, "Sam's Chili", "Weeknight")).Value;

        await Assert
            .That((await Listed(system, sam, null, "weeknight")).Select(r => r.Id))
            .IsEquivalentTo([mine.Id]);
        await Assert.That(await Listed(system, sam, null, "secret")).IsEmpty();
        await Assert.That(await Listed(system, sam, "secret")).IsEmpty();
        await Assert
            .That(string.Join(", ", (await Tags(system, sam)).Select(t => $"{t.Label} {t.Count}")))
            .IsEqualTo("Weeknight 1");
    }
}
