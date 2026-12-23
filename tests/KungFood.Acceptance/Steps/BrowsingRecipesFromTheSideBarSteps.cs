using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class BrowsingRecipesFromTheSideBarSteps(AppScreens screens, RecipeSeeder recipes)
{
    [Given("my household has a recipe {string} with the tags {string}")]
    public Task GivenARecipeWithTags(string title, string tags) =>
        recipes.AddAsync(title, "lentils", "Simmer.", tags.Split(", "));

    [When("I choose the cookbook {string} in the side bar")]
    public Task WhenIChooseTheCookbookInTheSideBar(string cookbook) =>
        screens.SideBar.ChooseCookbookAsync(cookbook);

    [Then("the address carries a cookbook")]
    public Task ThenTheAddressCarriesACookbook() =>
        screens.SideBar.ShouldCarryACookbookInTheAddressAsync();

    [Then("the side bar marks the cookbook {string} as chosen")]
    public Task ThenTheSideBarMarksTheCookbook(string cookbook) =>
        screens.SideBar.ShouldMarkTheCookbookAsync(cookbook);

    [Then("the first recipe starts in the top fifth of the screen")]
    public Task ThenTheFirstRecipeStartsInTheTopFifth() =>
        screens.SideBar.FirstRecipeShouldStartInTheTopFifthAsync();

    [Then("the first recipe starts in the top quarter of the screen")]
    public Task ThenTheFirstRecipeStartsInTheTopQuarter() =>
        screens.SideBar.FirstRecipeShouldStartInTheTopQuarterAsync();

    [Then("the chip row of cookbooks and tags scrolls sideways")]
    public Task ThenTheChipRowScrollsSideways() =>
        screens.SideBar.ChipRowShouldScrollSidewaysAsync();

    [Then("the page does not scroll sideways")]
    public Task ThenThePageDoesNotScrollSideways() =>
        screens.SideBar.PageShouldNotScrollSidewaysAsync();
}
