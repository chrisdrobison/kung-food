using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;

namespace KungFood.Specs.Recipes;

public class SearchingRecipes
{
    private static async Task<IReadOnlyList<RecipeListing>> Found(
        SpecSystem system,
        SignedUpAccount who,
        string? search
    ) =>
        (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(who.Caller, search)
            )
        ).Value;

    private static async Task<Recipe> Wrote(
        SpecSystem system,
        SignedUpAccount who,
        string title,
        string[]? lines = null,
        string[]? steps = null,
        string[]? notes = null
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    who.Caller,
                    title,
                    [
                        new IngredientGroupDraft(
                            null,
                            [
                                .. (lines ?? []).Select(l => new IngredientLineDraft(
                                    l,
                                    null,
                                    null,
                                    null,
                                    null,
                                    null
                                )),
                            ]
                        ),
                    ],
                    [new StepGroupDraft(null, [.. (steps ?? []).Select(s => new StepDraft(s))])],
                    Facts: new RecipeFactsDraft(Notes: notes)
                )
            )
        ).Value;

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    [Test]
    public async Task A_recipe_is_found_by_a_word_of_its_title_without_a_match_line()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var stew = await Wrote(system, sam, "Smoky Lentil Stew");
        await Wrote(system, sam, "Barley Soup");

        var found = await Found(system, sam, "lentil");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([stew.Id]);
        await Assert.That(found[0].Match).IsNull();
    }

    [Test]
    public async Task A_recipe_is_found_by_an_ingredient_and_says_which_line()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var soup = await Wrote(
            system,
            sam,
            "Barley Soup",
            lines: ["1 cup pearl barley", "2 cups Red Lentils, rinsed"]
        );
        await Wrote(system, sam, "Pancakes", lines: ["2 eggs"]);

        var found = await Found(system, sam, "red lentils");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([soup.Id]);
        await Assert
            .That(found[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Ingredient, "2 cups Red Lentils, rinsed"));
    }

    [Test]
    public async Task A_recipe_is_found_by_a_note_and_says_so()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var soup = await Wrote(
            system,
            sam,
            "Barley Soup",
            notes: ["Keeps for three days in the fridge."]
        );

        var found = await Found(system, sam, "fridge");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([soup.Id]);
        await Assert
            .That(found[0].Match)
            .IsEqualTo(
                new RecipeMatch(RecipeMatchKind.Note, "Keeps for three days in the fridge.")
            );
    }

    [Test]
    public async Task A_recipe_is_found_by_a_step_and_says_so()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var soup = await Wrote(system, sam, "Barley Soup", steps: ["Simmer until tender."]);

        var found = await Found(system, sam, "SIMMER");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([soup.Id]);
        await Assert
            .That(found[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Step, "Simmer until tender."));
    }

    [Test]
    public async Task The_match_is_the_title_first_then_an_ingredient_then_a_note_then_a_step()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Wrote(
            system,
            sam,
            "Lentil Stew",
            lines: ["1 cup lentils"],
            steps: ["Add the lentils."],
            notes: ["Lentils keep."]
        );
        await Wrote(
            system,
            sam,
            "Soup",
            lines: ["1 cup lentils"],
            steps: ["Add the lentils."],
            notes: ["Lentils keep."]
        );
        await Wrote(system, sam, "Chili", steps: ["Add the lentils."], notes: ["Lentils keep."]);
        await Wrote(system, sam, "Dal", steps: ["Add the lentils."]);

        var found = await Found(system, sam, "lentil");

        await Assert
            .That(found.ToDictionary(r => r.Title, r => r.Match?.Kind))
            .IsEquivalentTo(
                new Dictionary<string, RecipeMatchKind?>
                {
                    ["Lentil Stew"] = null,
                    ["Soup"] = RecipeMatchKind.Ingredient,
                    ["Chili"] = RecipeMatchKind.Note,
                    ["Dal"] = RecipeMatchKind.Step,
                }
            );
    }

    [Test]
    public async Task A_long_step_is_shown_as_a_snippet_of_at_most_120_characters_around_the_match()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var step = string.Concat(Enumerable.Repeat("Stir the pot slowly. ", 12)) + "Add saffron.";
        await Wrote(system, sam, "Paella", steps: [step]);

        var found = await Found(system, sam, "saffron");

        await Assert.That(found[0].Match!.Text.Length).IsLessThanOrEqualTo(120);
        await Assert.That(found[0].Match!.Text).Contains("saffron");
    }

    [Test]
    public async Task Case_and_accents_do_not_matter()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var salsa = await Wrote(system, sam, "Salsa", lines: ["2 Jalapeño peppers"]);

        var found = await Found(system, sam, "  JALAPENO ");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([salsa.Id]);
    }

    [Test]
    public async Task A_search_nothing_matches_is_empty()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Wrote(system, sam, "Barley Soup");

        await Assert.That(await Found(system, sam, "pancakes")).IsEmpty();
    }

    [Test]
    public async Task Another_household_s_matching_recipe_is_never_found()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await Wrote(system, alex, "Alex's Lentil Stew", lines: ["1 cup lentils"]);
        var mine = await Wrote(system, sam, "Sam's Lentil Soup");

        var found = await Found(system, sam, "lentil");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([mine.Id]);
    }

    [Test]
    public async Task A_blank_search_is_the_plain_list_in_the_usual_order()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Wrote(system, sam, "Soup");
        await Wrote(system, sam, "Apple pie", lines: ["apples"]);
        var plain = await Found(system, sam, null);

        await Assert
            .That((await Found(system, sam, "   ")).Select(r => r.Id))
            .IsEquivalentTo(plain.Select(r => r.Id));
        await Assert.That(plain.Select(r => r.Title)).IsEquivalentTo(["Apple pie", "Soup"]);
        await Assert.That(plain.All(r => r.Match is null)).IsTrue();
    }

    [Test]
    public async Task A_search_of_more_than_200_characters_is_refused()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var refused = await system.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam.Caller, new string('a', 201))
        );
        var allowed = await system.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam.Caller, " " + new string('a', 200) + " ")
        );

        await Assert.That(refused.HasError<SearchTooLong>()).IsTrue();
        await Assert.That(allowed.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_changed_recipe_is_found_by_its_new_text_and_not_its_old()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(system, sam, "Soup", lines: ["1 cup lentils"]);

        var updated = await system.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam.Caller,
                made.Id,
                made.Version,
                "Soup",
                [
                    new IngredientGroupDraft(
                        null,
                        [new IngredientLineDraft("1 cup barley", null, null, null, null, null)]
                    ),
                ],
                []
            )
        );

        await Assert.That(updated.IsSuccess).IsTrue();
        await Assert.That(await Found(system, sam, "lentils")).IsEmpty();
        await Assert
            .That((await Found(system, sam, "barley")).Select(r => r.Id))
            .IsEquivalentTo([made.Id]);
    }

    [Test]
    public async Task A_deleted_recipe_is_not_found()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var made = await Wrote(system, sam, "Lentil Soup");
        await system.Send<Result>(new DeleteRecipe(sam.Caller, made.Id));

        await Assert.That(await Found(system, sam, "lentil")).IsEmpty();
    }
}
