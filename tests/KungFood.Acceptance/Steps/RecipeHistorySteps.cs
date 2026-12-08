using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class RecipeHistorySteps(AppScreens screens)
{
    [When("I replace line {int} of ingredient group {int} with {string}")]
    public Task WhenIReplaceTheIngredient(int line, int group, string text) =>
        screens.Editor.ReplaceIngredientAsync(group, line, text);

    [When("I open the history of the recipe")]
    public Task WhenIOpenTheHistory() => screens.History.OpenAsync();

    [Then("the history lists versions {int} and {int} saved by {string}")]
    public Task ThenTheHistoryListsTwo(int first, int second, string savedBy) =>
        screens.History.ShouldListVersionsAsync([first, second], savedBy);

    [Then("the history lists versions {int}, {int} and {int} saved by {string}")]
    public Task ThenTheHistoryListsThree(int first, int second, int third, string savedBy) =>
        screens.History.ShouldListVersionsAsync([first, second, third], savedBy);

    [Then("version {int} says {string}")]
    public Task ThenVersionSays(int version, string sentence) =>
        screens.History.ShouldSayAsync(version, sentence);

    [When("I restore version {int}")]
    public Task WhenIRestoreVersion(int version) => screens.History.RestoreAsync(version);

    [When("I go back to the recipe")]
    public Task WhenIGoBackToTheRecipe() => screens.History.GoBackToTheRecipeAsync();

    [Then("the recipe shows {string} of {string}")]
    public Task ThenTheRecipeShows(string amount, string food) =>
        screens.History.ShouldShowAmountAsync(amount, food);
}
