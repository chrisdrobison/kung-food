using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ControlSizesSteps(AppScreens screens)
{
    [Then("the button or link {string} is {int} pixels high")]
    public Task ThenTheButtonOrLinkIsHigh(string name, int height) =>
        screens.ControlSizes.ShouldHaveButtonHeightAsync(name, height);

    [Then("the field {string} is {int} pixels high")]
    public Task ThenTheFieldIsHigh(string label, int height) =>
        screens.ControlSizes.ShouldHaveFieldHeightAsync(label, height);

    [Then(
        "every button, link and field on the screen has a tap area of at least {int} by {int} pixels"
    )]
    public Task ThenEveryControlHasATapArea(int width, int height) =>
        screens.ControlSizes.EveryControlShouldHaveATapAreaAsync(width, height);

    [Then("the pantry row of {string} is at most {int} pixels high")]
    public Task ThenThePantryRowIsAtMost(string foodId, int height) =>
        screens.Pantry.RowShouldBeAtMostAsync(foodId, height);

    [Then("the pantry row of {string} is at least {int} pixels high")]
    public Task ThenThePantryRowIsAtLeast(string foodId, int height) =>
        screens.Pantry.RowShouldBeAtLeastAsync(foodId, height);

    [Then("the shopping row of {string} is at most {int} pixels high")]
    public Task ThenTheShoppingRowIsAtMost(string foodId, int height) =>
        screens.Shopping.RowShouldBeAtMostAsync(foodId, height);

    [Then("the shopping row of {string} is at least {int} pixels high")]
    public Task ThenTheShoppingRowIsAtLeast(string foodId, int height) =>
        screens.Shopping.RowShouldBeAtLeastAsync(foodId, height);
}
