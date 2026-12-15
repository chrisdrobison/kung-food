using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class StockingThePantryByHandSteps(AppScreens screens)
{
    [When("I open my pantry")]
    public Task WhenIOpenMyPantry() => screens.Pantry.OpenAsync();

    [When("I add the location {string} to the pantry")]
    public Task WhenIAddTheLocation(string name) => screens.Pantry.AddLocationAsync(name);

    [When("I add {string} to {string} in the pantry")]
    public Task WhenIAddAFood(string search, string location) =>
        screens.Pantry.AddFoodAsync(location, search);

    [When("I put the checked items of the shopping list in the pantry")]
    public Task WhenIPutTheCheckedItemsInThePantry() => screens.Shopping.PutCheckedInPantryAsync();

    [Then("the pantry shows {string} under {string} as {string}")]
    public Task ThenThePantryShows(string foodId, string location, string state) =>
        screens.Pantry.ShouldShowAsync(location, foodId, state);
}
