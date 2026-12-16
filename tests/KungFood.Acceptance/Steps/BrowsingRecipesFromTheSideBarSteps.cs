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

    [When("I choose the tag {string} in the side bar")]
    public Task WhenIChooseTheTagInTheSideBar(string tag) => screens.SideBar.ChooseTagAsync(tag);

    [Then("the address carries the tag {string}")]
    public Task ThenTheAddressCarriesTheTag(string tag) =>
        screens.SideBar.ShouldCarryTheTagInTheAddressAsync(tag);

    [Then("the side bar marks the tag {string} as chosen")]
    public Task ThenTheSideBarMarksTheTag(string tag) => screens.SideBar.ShouldMarkTheTagAsync(tag);

    [Then("the first recipe starts in the top fifth of the screen")]
    public Task ThenTheFirstRecipeStartsInTheTopFifth() =>
        screens.SideBar.FirstRecipeShouldStartInTheTopFifthAsync();

    [Then("the chip row of cookbooks and tags scrolls sideways")]
    public Task ThenTheChipRowScrollsSideways() =>
        screens.SideBar.ChipRowShouldScrollSidewaysAsync();

    [Then("the page does not scroll sideways")]
    public Task ThenThePageDoesNotScrollSideways() =>
        screens.SideBar.PageShouldNotScrollSidewaysAsync();
}
