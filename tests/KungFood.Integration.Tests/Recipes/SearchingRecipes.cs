using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Recipes;

public class SearchingRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<IReadOnlyList<RecipeListing>> SearchRecipesAsync(
        Caller who,
        string? search
    ) => (await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who, search))).Value;

    private async Task<Recipe> CreateRecipeAsync(
        Caller who,
        string title,
        string[]? lines = null,
        string[]? steps = null,
        string[]? notes = null,
        int? prep = null,
        int? cook = null
    ) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    title,
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                .. (lines ?? []).Select(l => new IngredientLineInput(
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
                    [new StepGroupInput(null, [.. (steps ?? []).Select(s => new StepInput(s))])],
                    Facts: new RecipeFactsInput(PrepMinutes: prep, CookMinutes: cook, Notes: notes)
                )
            )
        ).Value;

    [Test]
    public async Task A_long_step_is_shown_as_a_snippet_of_at_most_120_characters_around_the_match()
    {
        var sam = await App.CreateHouseholdAsync();
        var step = string.Concat(Enumerable.Repeat("Stir the pot slowly. ", 12)) + "Add saffron.";
        await CreateRecipeAsync(sam, "Paella", steps: [step], prep: 15, cook: 45);

        var found = await SearchRecipesAsync(sam, "saffron");

        await Assert.That(found[0].ShownMinutes).IsEqualTo(60);

        await Assert.That(found[0].Match!.Text.Length).IsLessThanOrEqualTo(120);
        await Assert.That(found[0].Match!.Text).Contains("saffron");
    }

    [Test]
    public async Task A_blank_search_is_the_plain_list_in_the_usual_order()
    {
        var sam = await App.CreateHouseholdAsync();
        await CreateRecipeAsync(sam, "Soup");
        await CreateRecipeAsync(sam, "Apple pie", lines: ["apples"]);
        var plain = await SearchRecipesAsync(sam, null);

        await Assert
            .That((await SearchRecipesAsync(sam, "   ")).Select(r => r.Id))
            .IsEquivalentTo(plain.Select(r => r.Id), CollectionOrdering.Matching);
        await Assert
            .That(plain.Select(r => r.Title))
            .IsEquivalentTo(["Apple pie", "Soup"], CollectionOrdering.Matching);
        await Assert.That(plain.All(r => r.Match is null)).IsTrue();
    }

    [Test]
    public async Task A_search_of_more_than_200_characters_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();

        var refused = await App.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam, new string('a', 201))
        );
        var allowed = await App.Send<Result<IReadOnlyList<RecipeListing>>>(
            new ListRecipes(sam, " " + new string('a', 200) + " ")
        );

        await Assert.That(refused.HasError<SearchTooLong>()).IsTrue();
        await Assert.That(allowed.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Inside_one_recipe_an_ingredient_match_comes_before_a_note_and_a_note_before_a_step()
    {
        var sam = await App.CreateHouseholdAsync();
        await CreateRecipeAsync(
            sam,
            "Ingredient",
            lines: ["fresh saffron"],
            notes: ["saffron"],
            steps: ["saffron"]
        );
        await CreateRecipeAsync(sam, "Note", notes: ["saffron"], steps: ["saffron"]);
        await CreateRecipeAsync(sam, "Step", steps: ["Add saffron."]);

        var found = await SearchRecipesAsync(sam, "saffron");

        await Assert
            .That(found.Select(r => (r.Title, r.Match!.Kind)))
            .IsEquivalentTo([
                ("Ingredient", RecipeMatchKind.Ingredient),
                ("Note", RecipeMatchKind.Note),
                ("Step", RecipeMatchKind.Step),
            ]);
    }
}
