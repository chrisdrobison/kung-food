using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class SearchingRecipesSteps(AppScreens screens)
{
    [When("I search my recipes for {string}")]
    public Task WhenISearchMyRecipesFor(string text) => screens.Search.SearchForAsync(text);

    [Then("the search lists {string} alone")]
    public Task ThenTheSearchListsAlone(string title) => screens.Search.ShouldListOnlyAsync(title);

    [Then("the result {string} says {string}")]
    public Task ThenTheResultSays(string title, string matchLine) =>
        screens.Search.ShouldSayWhereAsync(title, matchLine);

    [When("I clear the search")]
    public Task WhenIClearTheSearch() => screens.Search.ClearWithTheFieldButtonAsync();

    [Then("my recipes list shows {string} and {string}")]
    public Task ThenMyRecipesListShows(string first, string second) =>
        screens.Search.ShouldListBothAsync(first, second);

    [Then("my recipes list shows {string}")]
    public Task ThenMyRecipesListShows(string title) => screens.Search.ShouldListOnlyAsync(title);

    [Then("I am told no recipes match {string}")]
    public Task ThenIAmToldNoRecipesMatch(string text) =>
        screens.Search.ShouldSayNothingMatchesAsync(text);

    [When("I choose Clear search")]
    public Task WhenIChooseClearSearch() => screens.Search.ClearWithTheMessageButtonAsync();
}
