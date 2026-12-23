using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class TonightSteps(AppScreens screens)
{
    [When("I open Tonight")]
    public Task WhenIOpenTonight() => screens.Tonight.OpenAsync();

    [Then("tonight's dinner is {string}")]
    public Task ThenTonightsDinnerIs(string title) => screens.Tonight.ShouldHaveDinnerAsync(title);

    [When("I save that I cooked it in cook mode")]
    public Task WhenISaveThatICookedIt() => screens.Tonight.SaveCookFromCookModeAsync();

    [Then("Tonight says {string}")]
    public Task ThenTonightSays(string words) => screens.Tonight.ShouldSayAsync(words);

    [When("I open my account from Tonight")]
    public Task WhenIOpenMyAccountFromTonight() => screens.Account.OpenYourAccountAsync();

    [Then("my account page shows {string}")]
    public Task ThenMyAccountPageShows(string name) =>
        screens.Account.ShouldShowAccountPageAsync(name);
}
