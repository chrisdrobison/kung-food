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

    [When("I change the scale in cook mode to {string}")]
    public Task WhenIChangeTheScale(string label) => screens.CookMode.ChangeScaleAsync(label);

    [When("I open cook mode")]
    public Task WhenIOpenCookMode() => screens.CookMode.OpenAsync();

    [When("I start cooking")]
    public Task WhenIStartCooking() => screens.CookMode.StartCookingAsync();

    [When("I go to the next step {int} times")]
    public Task WhenIGoToTheNextStep(int times) => screens.CookMode.GoToNextAsync(times);

    [Then("I am at step {int} of {int}")]
    public Task ThenIAmAtStep(int step, int total) =>
        screens.CookMode.ShouldBeAtStepAsync(step, total);

    [Then("the step lists {string} as {string}")]
    public Task ThenTheStepLists(string ingredient, string amount) =>
        screens.CookMode.ShouldListAsync(ingredient, amount);

    [When("I tick {string} in the ingredient list")]
    public Task WhenITick(string ingredient) => screens.CookMode.TickAsync(ingredient);

    [When("I leave cook mode")]
    public Task WhenILeave() => screens.CookMode.LeaveAsync();

    [When("I finish cooking")]
    public Task WhenIFinish() => screens.CookMode.FinishAsync();

    [When("I leave saying how it was for later")]
    public Task WhenILeaveItForLater() => screens.CookMode.ChooseLaterAsync();

    [Then("{string} is still ticked in the ingredient list")]
    public Task ThenStillTicked(string ingredient) =>
        screens.CookMode.ShouldHaveTickedAsync(ingredient);

    [Given("my household has a recipe {string} whose third step says to simmer for 30 minutes")]
    public Task GivenARecipeThatSimmers(string title) => recipes.AddSimmeringAsync(title);

    [When("I start the timer {string}")]
    public Task WhenIStartTheTimer(string label) => screens.CookMode.StartTimerAsync(label);

    [Then("the timer {string} shows about {int} minutes left")]
    public Task ThenTheTimerShows(string name, int minutes) =>
        screens.CookMode.ShouldCountDownAsync(name, minutes);

    [When("I go to the step of the timer {string}")]
    public Task WhenIGoToTheTimer(string name) => screens.CookMode.GoToTimerAsync(name);

    [When("I pause the timer {string}")]
    public Task WhenIPauseTheTimer(string name) => screens.CookMode.PauseTimerAsync(name);

    [Then("the timer {string} is paused")]
    public Task ThenTheTimerIsPaused(string name) => screens.CookMode.ShouldBePausedAsync(name);

    [When("I cancel the timer {string}")]
    public Task WhenICancelTheTimer(string name) => screens.CookMode.CancelTimerAsync(name);
}
