using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class CookModeSteps(AppScreens screens, RecipeSeeder recipes)
{
    [Given("my household has a recipe {string} with four steps, the third using {string}")]
    public Task GivenARecipeWithFourSteps(string title, string ingredient) =>
        recipes.AddCookableAsync(title);

    [When("I scale the recipe to {string}")]
    public Task WhenIScaleTheRecipe(string label) => screens.CookMode.ScaleAsync(label);

    [When("I open cook mode")]
    public Task WhenIOpenCookMode() => screens.CookMode.OpenAsync();

    [When("I go to the next step {int} times")]
    public Task WhenIGoToTheNextStep(int times) => screens.CookMode.GoToNextAsync(times);

    [Then("I am at step {int} of {int}")]
    public Task ThenIAmAtStep(int step, int total) => screens.CookMode.ShouldBeAtAsync(step, total);

    [Then("the step lists {string} as {string}")]
    public Task ThenTheStepLists(string ingredient, string amount) =>
        screens.CookMode.ShouldListAsync(ingredient, amount);

    [When("I tick {string} in the ingredient list")]
    public Task WhenITick(string ingredient) => screens.CookMode.TickAsync(ingredient);

    [When("I leave cook mode")]
    public Task WhenILeave() => screens.CookMode.LeaveAsync();

    [When("I finish cooking")]
    public Task WhenIFinish() => screens.CookMode.FinishAsync();

    [Then("{string} is still ticked in the ingredient list")]
    public Task ThenStillTicked(string ingredient) =>
        screens.CookMode.ShouldHaveTickedAsync(ingredient);
}
