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

    [When("I type {string} for {string} in the pantry's add box and press Enter")]
    public Task WhenITypeAndPressEnter(string words, string location) =>
        screens.Pantry.EnterInAddBoxAsync(location, words);

    [Then("the pantry shows my own item {string} under {string} as {string}")]
    public Task ThenThePantryShowsMyOwnItem(string name, string location, string state) =>
        screens.Pantry.ShouldShowOwnItemAsync(location, name, state);

    [When("I search for {string} in the pantry's add box")]
    public Task WhenISearchInTheAddBox(string search) => screens.Pantry.SearchInAddBoxAsync(search);

    [Then("the foods found have moved nothing under the add box")]
    public Task ThenNothingHasMoved() => screens.Pantry.FirstLocationShouldNotHaveMovedAsync();

    [When("I put the checked items of the shopping list in the pantry")]
    public Task WhenIPutTheCheckedItemsInThePantry() => screens.Shopping.PutCheckedInPantryAsync();

    [When("I set {string} to {string} in the pantry")]
    public Task WhenISetTheState(string foodId, string state) =>
        screens.Pantry.SetStateAsync(foodId, state);

    [When("I move {string} to {string} in the pantry")]
    public Task WhenIMove(string foodId, string location) =>
        screens.Pantry.MoveAsync(foodId, location);

    [Then("the three locations sit side by side")]
    public Task ThenSideBySide() => screens.Pantry.LocationsShouldSitSideBySideAsync();

    [Then("the three locations sit one under the other")]
    public Task ThenOneUnderTheOther() => screens.Pantry.LocationsShouldSitOneUnderTheOtherAsync();

    [Then("the pantry shows {string} under {string} as {string}")]
    public Task ThenThePantryShows(string foodId, string location, string state) =>
        screens.Pantry.ShouldShowAsync(location, foodId, state);
}
