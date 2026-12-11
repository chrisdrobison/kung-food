using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ShoppingWithoutAConnectionSteps(
    AppScreens screens,
    Device device,
    SecondDevice second
)
{
    [When("my connection is lost")]
    public Task WhenMyConnectionIsLost() => device.SetOfflineAsync(true);

    [When("I tick off {string} on the shopping list without a connection")]
    public Task WhenITickOffWithoutAConnection(string food) =>
        screens.Shopping.TickWithoutAConnectionAsync(food);

    [When("I add {string} to the shopping list without a connection")]
    public Task WhenIAddWithoutAConnection(string text) =>
        screens.Shopping.AddItemWithoutAConnectionAsync(text);

    // The dev server has no service worker, so the app cannot be reloaded with no connection at all:
    // the page and the live connection work and only the shopping list's own requests are cut.
    [When("I reopen the app with the server out of reach")]
    public async Task WhenIReopenTheAppWithTheServerOutOfReach()
    {
        await device.CutOffShoppingListAsync();
        await device.SetOfflineAsync(false);
        await screens.Shopping.ReopenAsync();
    }

    [When("the server can be reached again")]
    public async Task WhenTheServerCanBeReachedAgain()
    {
        await device.RestoreShoppingListAsync();
        await device.SetOfflineAsync(true);
        await device.SetOfflineAsync(false);
    }

    [Then("the shopping list says {int} changes are waiting")]
    public Task ThenChangesAreWaiting(int count) =>
        screens.Shopping.ShouldSayChangesAreWaitingAsync(count);

    [Then("the shopping list shows {string}")]
    public Task ThenTheListShows(string text) => screens.Shopping.ShouldShowItemAsync(text);

    [Then("no changes are waiting on the shopping list")]
    public Task ThenNothingIsWaiting() => screens.Shopping.ShouldHaveNoChangesWaitingAsync();

    [Then("my second device shows {string} ticked off on the shopping list")]
    public Task ThenMySecondDeviceShowsItTicked(string food) =>
        second.Screens.Shopping.ShouldBeTickedAsync(food);
}
