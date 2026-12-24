using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class FollowingTheShoppingListLiveSteps(
    AppScreens screens,
    SecondDevice second,
    Visitor visitor
)
{
    [Given("my second device is signed in to the same account with the shopping list open")]
    public async Task GivenMySecondDeviceHasTheListOpen()
    {
        await second.StartAsync();
        await second.Screens.SignIn.OpenAsync();
        await second.Screens.SignIn.ContinueWithGoogleAsync();
        await second.Screens.Google.ChooseAccountAsync(visitor.GoogleEmail, visitor.Name);
        await second.Screens.Account.ShouldShowSignedInAsAsync(visitor.Name);
        await second.Screens.Shopping.OpenAsync();
        await second.Screens.Shopping.MarkThePageAsync();
    }

    [When("I add {string} to the shopping list")]
    public Task WhenIAddAnItem(string text) => screens.Shopping.AddItemAsync(text);

    [Then("my second device shows {string} on the shopping list without a reload")]
    public async Task ThenMySecondDeviceShowsIt(string text)
    {
        await second.Screens.Shopping.ShouldShowItemAsync(text);
        await second.Screens.Shopping.ShouldNotHaveReloadedAsync();
    }

    [When("I change the amount of {string} on the shopping list to {string}")]
    public Task WhenIChangeTheAmount(string food, string amount) =>
        screens.Shopping.ChangeAmountAsync(food, amount);

    [Then("my second device shows {string} of {string} on the shopping list without a reload")]
    public async Task ThenMySecondDeviceShowsTheAmount(string amount, string food)
    {
        await second.Screens.Shopping.ShouldShowAmountAsync(food, amount);
        await second.Screens.Shopping.ShouldNotHaveReloadedAsync();
    }
}
