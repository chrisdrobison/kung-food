using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Foods;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class NamingFoodsOnRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<Recipe> CreateRecipeAsync(Caller who, string title, params string[] lines) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    title,
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                .. lines.Select(l => new IngredientLineInput(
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
                    [new StepGroupInput(null, [new StepInput("Mix.")])]
                )
            )
        ).Value;

    private async Task<Recipe> Read(Caller who, Guid id) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(who, id))).Value;

    private async Task<IReadOnlyList<RecipeListing>> SearchRecipesAsync(
        Caller who,
        string search
    ) => (await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who, search))).Value;

    [Test]
    public async Task A_line_read_names_its_food_with_category_and_aisle()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreateRecipeAsync(sam, "Shortbread", "1 cup unsalted butter, softened");

        var read = await Read(sam, made.Id);

        var line = read.IngredientGroups.Single().Lines.Single();
        await Assert.That(line.KnownFood?.Id).IsEqualTo("butter");
        await Assert.That(line.KnownFood?.Name).IsEqualTo("Butter");
        await Assert.That(line.KnownFood?.Category).IsEqualTo(FoodCategory.Dairy);
        await Assert.That(line.KnownFood?.Aisle).IsEqualTo(FoodAisle.DairyAndEggs);
    }

    [Test]
    public async Task A_line_with_a_food_the_catalogue_does_not_know_names_no_food()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreateRecipeAsync(sam, "Potion", "2 tbsp dragon scales", "1 pinch pepper");

        var read = await Read(sam, made.Id);

        await Assert
            .That(read.IngredientGroups.Single().Lines.Count(l => l.KnownFood is null))
            .IsEqualTo(2);
    }

    [Test]
    public async Task A_search_for_another_name_of_a_food_finds_the_recipe_and_says_which_line()
    {
        var sam = await App.CreateHouseholdAsync();
        var salad = await CreateRecipeAsync(
            sam,
            "Potato Salad",
            "1 kg potatoes",
            "2 green onions, sliced"
        );
        await CreateRecipeAsync(sam, "Plain Rice", "1 cup rice");

        var found = await SearchRecipesAsync(sam, "scallions");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([salad.Id]);
        await Assert
            .That(found[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Ingredient, "2 green onions, sliced"));
    }

    [Test]
    public async Task A_search_for_a_word_of_the_line_itself_still_finds_it_as_before()
    {
        var sam = await App.CreateHouseholdAsync();
        var salad = await CreateRecipeAsync(sam, "Salad", "2 green onions, sliced");

        var found = await SearchRecipesAsync(sam, "green onions");

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([salad.Id]);
    }

    [Test]
    public async Task A_search_for_a_food_nothing_has_finds_nothing_and_an_unknown_food_changes_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        await CreateRecipeAsync(sam, "Potion", "2 tbsp dragon scales");

        await Assert.That(await SearchRecipesAsync(sam, "scallions")).IsEmpty();
        await Assert.That((await SearchRecipesAsync(sam, "dragon")).Count).IsEqualTo(1);
    }
}
