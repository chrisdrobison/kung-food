using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class PublishingACookbookSteps(AppScreens screens, SignedOutReader reader)
{
    private string _link = "";

    [When("I turn on the public page of this cookbook")]
    public async Task WhenITurnOnThePublicPage() =>
        _link = await screens.CookbookSharing.TurnOnThePublicPageAsync();

    [When("someone who is signed out and has JavaScript off opens the link")]
    public async Task WhenTheyOpenTheLink()
    {
        await reader.StartAsync();
        await reader.Page.OpenAsync(_link);
    }

    [Then("they see the cookbook {string} with the recipes {string} then {string}")]
    public Task ThenTheySeeTheCookbook(string name, string first, string second) =>
        reader.Page.ShouldShowTheCookbookAsync(name, first, second);

    [When("they open the recipe {string} from the page")]
    public Task WhenTheyOpenTheRecipe(string title) => reader.Page.OpenTheRecipeAsync(title);

    [Then("they see the ingredient {string} and the step {string}")]
    public Task ThenTheySeeTheMethod(string ingredient, string step) =>
        reader.Page.ShouldShowTheMethodAsync(ingredient, step);
}
