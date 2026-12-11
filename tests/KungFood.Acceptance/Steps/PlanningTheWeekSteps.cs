using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class PlanningTheWeekSteps(AppScreens screens)
{
    [When("I open my plan")]
    public Task WhenIOpenMyPlan() => screens.Plan.OpenAsync();

    [When("I go to next week on my plan")]
    public Task WhenIGoToNextWeek() => screens.Plan.GoToNextWeekAsync();

    [When("I add the planned week to the shopping list")]
    public Task WhenIAddTheWeek() => screens.Plan.AddTheWeekToTheShoppingListAsync();

    [When("I follow the link to the shopping list")]
    public Task WhenIFollowTheLink() => screens.Plan.FollowTheShoppingListLinkAsync();

    [When("I plan {string} on {string}")]
    public Task WhenIPlanOn(string title, string day) => screens.Plan.AddRecipeAsync(title, day);

    [When("I move the meal {string} to {string} with the keyboard")]
    public Task WhenIMoveWithTheKeyboard(string title, string day) =>
        screens.Plan.MoveWithTheKeyboardAsync(title, day);

    [When("I plan the recipe for {string} of this week")]
    public Task WhenIPlanTheRecipeFor(string day) => screens.Plan.PlanTheOpenRecipeAsync(day);

    [When("I plan leftovers of {string} on {string} at the offered scale")]
    public Task WhenIPlanLeftoversAtTheOfferedScale(string title, string day) =>
        screens.Plan.PlanLeftoversAsync(title, day, false);

    [When("I plan leftovers of {string} on {string} leaving the scale as it is")]
    public Task WhenIPlanLeftoversLeavingTheScale(string title, string day) =>
        screens.Plan.PlanLeftoversAsync(title, day, true);

    [When("I move the leftovers of {string} to {string}")]
    public Task WhenIMoveTheLeftovers(string title, string day) =>
        screens.Plan.MoveLeftoversAsync(title, day);

    [Then("{string} lists the leftovers of {string} cooked on {string}")]
    public Task ThenListsTheLeftovers(string day, string title, string cooked) =>
        screens.Plan.ShouldListLeftoversAsync(day, title, cooked);

    [Then("moving the leftovers of {string} does not offer {string}")]
    public Task ThenMovingTheLeftoversDoesNotOffer(string title, string day) =>
        screens.Plan.ShouldNotOfferLeftoversMoveAsync(title, day);

    [Then("{string} lists the meal {string} for everyone")]
    public Task ThenListsTheMealForEveryone(string day, string title) =>
        screens.Plan.ShouldListForEveryoneAsync(day, title);

    [Then("{string} lists the meal {string} at {string}")]
    public Task ThenListsTheMealAt(string day, string title, string scale) =>
        screens.Plan.ShouldListAtScaleAsync(day, title, scale);

    [Then("{string} lists no meals")]
    public Task ThenListsNoMeals(string day) => screens.Plan.ShouldListNoMealsAsync(day);

    [Then("the recipe says it is planned for {string}")]
    public Task ThenTheRecipeSaysItIsPlanned(string day) =>
        screens.Plan.ShouldSayPlannedForAsync(day);
}
