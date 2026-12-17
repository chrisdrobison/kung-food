using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class SeeingWhatHappenedInASharedCookbookSteps(AppScreens screens)
{
    [Then("the cookbook {string} says {string}")]
    public Task ThenTheTileSays(string cookbook, string text) =>
        screens.CookbookActivity.ShouldShowOnTheTileAsync(cookbook, text);

    [Then("the cookbook {string} has nothing new")]
    public Task ThenTheTileHasNothingNew(string cookbook) =>
        screens.CookbookActivity.ShouldShowNothingNewOnTheTileAsync(cookbook);

    [When("I open the cookbook {string}")]
    public Task WhenIOpenTheCookbook(string cookbook) =>
        screens.CookbookActivity.OpenTheCookbookAsync(cookbook);

    [When("I open its activity")]
    public Task WhenIOpenTheActivity() => screens.CookbookActivity.OpenAsync();

    [Then("the activity says {string} of {string} commented on {string}: {string}, and it is new")]
    public Task ThenTheActivityShowsNew(
        string person,
        string household,
        string recipe,
        string comment
    ) => screens.CookbookActivity.ShouldListAsNewAsync(person, household, recipe, comment);

    [When("I go back to my cookbooks")]
    public Task WhenIGoBack() => screens.CookbookActivity.GoBackToTheCookbooksAsync();

    [When("I close the activity")]
    public Task WhenICloseTheActivity() => screens.CookbookActivity.CloseAsync();
}
