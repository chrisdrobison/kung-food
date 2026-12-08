using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ReadingRecipesSteps(AppScreens screens, RecipeSeeder recipes)
{
    [Given("my household has a recipe {string} with the ingredient {string} and the step {string}")]
    public Task GivenMyHouseholdHasARecipe(string title, string ingredient, string step) =>
        recipes.AddAsync(title, ingredient, step);

    [When("I open my recipes")]
    public Task WhenIOpenMyRecipes() => screens.Recipes.OpenListAsync();

    [When("I open the recipe {string}")]
    public Task WhenIOpenTheRecipe(string title) => screens.Recipes.OpenRecipeAsync(title);

    [Then("I see the ingredient {string} and the step {string}")]
    public Task ThenISeeTheRecipe(string ingredient, string step) =>
        screens.Recipes.ShouldShowAsync(ingredient, step);

    [Then("I am told there are no recipes yet and offered to add one")]
    public Task ThenIAmToldThereAreNoRecipes() => screens.Recipes.ShouldBeEmptyWithAWayToAddAsync();
}
