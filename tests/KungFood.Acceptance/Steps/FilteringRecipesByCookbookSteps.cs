using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class FilteringRecipesByCookbookSteps(AppScreens screens)
{
    [When("I filter my recipes by the cookbook {string}")]
    public Task WhenIFilterByTheCookbook(string name) => screens.Search.FilterByCookbookAsync(name);

    [When("I filter my recipes by any cookbook")]
    public Task WhenIFilterByAnyCookbook() => screens.Search.FilterByCookbookAsync("Any cookbook");
}
