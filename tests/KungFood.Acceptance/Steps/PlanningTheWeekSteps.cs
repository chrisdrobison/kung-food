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

    [When("I go to the next week of my plan")]
    public Task WhenIGoToTheNextWeekOfMyPlan() =>
        screens.Plan.GoToNextWeekAsync(expectEmpty: false);

    [When("I add the planned week to the shopping list")]
    public async Task WhenIAddTheWeek()
    {
        await screens.Plan.ChooseWhatToBuyAsync();
        await screens.Plan.AddTheChosenThingsAsync();
    }

    [When("I choose what to buy for the planned week")]
    public Task WhenIChooseWhatToBuy() => screens.Plan.ChooseWhatToBuyAsync();

    [Then("the shopping panel says {string}")]
    public Task ThenTheShoppingPanelSays(string words) =>
        screens.Plan.ShouldSayBeforeAddingAsync(words);

    [When("I untick {string} among the things to buy")]
    public Task WhenIUntickTheThing(string name) => screens.Plan.UntickTheThingAsync(name);

    [When("I add the chosen things to the shopping list")]
    public Task WhenIAddTheChosenThings() => screens.Plan.AddTheChosenThingsAsync();

    [When("I plan {string} on {string}")]
    public Task WhenIPlanOn(string title, string day) => screens.Plan.AddRecipeAsync(title, day);

    [When("I plan leftovers for {string}")]
    public Task WhenIPlanLeftoversFor(string day) => screens.Plan.AddUnlinkedLeftoversAsync(day);

    [When("I plan something else, {string}, on {string}")]
    public Task WhenIPlanSomethingElse(string title, string day) =>
        screens.Plan.AddSomethingElseAsync(title, day);

    [When("I plan {string} for today")]
    public Task WhenIPlanForToday(string title) => screens.Plan.AddRecipeTodayAsync(title);

    [When("I reload my plan")]
    public Task WhenIReloadMyPlan() => screens.Plan.ReloadAsync();

    [When("I choose to record the meal {string}")]
    public Task WhenIChooseToRecord(string title) => screens.Plan.ChooseToRecordAsync(title);

    [Then("the meal {string} asks how it went")]
    public Task ThenTheMealAsks(string title) => screens.Plan.ShouldAskHowItWentAsync(title);

    [Then("the meal {string} does not ask how it went")]
    public Task ThenTheMealDoesNotAsk(string title) =>
        screens.Plan.ShouldNotAskHowItWentAsync(title);

    [Then("the meal {string} is shown as cooked")]
    public Task ThenTheMealIsCooked(string title) => screens.Plan.ShouldShowCookedAsync(title);

    [Then("the meal {string} shows {string} for {string}")]
    public Task ThenTheMealShowsTheVerdict(string title, string verdict, string eater) =>
        screens.Plan.ShouldShowVerdictAsync(title, verdict, eater);

    [Then("the cook form shows today's date and a row for {string} and for {string}")]
    public async Task ThenTheCookFormIsFilledIn(string first, string second) =>
        await screens.CookLog.ShouldShowTheFormFilledInAsync(
            await screens.Plan.ReadTodayDateAsync(),
            first,
            second
        );

    [When("I move the meal {string} to {string} with the keyboard")]
    public Task WhenIMoveWithTheKeyboard(string title, string day) =>
        screens.Plan.MoveWithTheKeyboardAsync(title, day);

    [When("I drag {string} from the shelf onto {string}")]
    public Task WhenIDragFromTheShelf(string title, string day) =>
        screens.Plan.DragFromTheShelfAsync(title, day);

    [When("I hold {string} and tap {string}")]
    public Task WhenIHoldAndTap(string title, string day) =>
        screens.Plan.HoldAndTapAsync(title, day);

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
