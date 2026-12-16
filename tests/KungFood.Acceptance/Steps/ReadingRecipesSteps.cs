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

    [Given("my household has a recipe {string} with the ingredient {string} and {int} steps")]
    public Task GivenMyHouseholdHasARecipeWithManySteps(
        string title,
        string ingredient,
        int steps
    ) => recipes.AddWithStepsAsync(title, ingredient, steps);

    [Given("my window is {int} by {int} pixels")]
    public Task GivenMyWindowIs(int width, int height) =>
        screens.Recipes.SetWindowAsync(width, height);

    [When("I scroll to the last step")]
    public Task WhenIScrollToTheLastStep() => screens.Recipes.ScrollToTheLastStepAsync();

    [Then("the ingredient {string} is inside the window")]
    public Task ThenTheIngredientIsInsideTheWindow(string ingredient) =>
        screens.Recipes.IngredientShouldBeInTheWindowAsync(ingredient, aboveTheTabBar: false);

    [Then("the ingredient {string} is inside the window and above the tab bar")]
    public Task ThenTheIngredientIsAboveTheTabBar(string ingredient) =>
        screens.Recipes.IngredientShouldBeInTheWindowAsync(ingredient, aboveTheTabBar: true);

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
