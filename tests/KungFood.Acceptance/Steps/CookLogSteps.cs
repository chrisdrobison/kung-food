using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class CookLogSteps(AppScreens screens, EaterSeeder eaters)
{
    [Given("my household has a child {string}")]
    public Task GivenMyHouseholdHasAChild(string name) => eaters.AddAsync(name);

    [When("I record that I cooked it, with {string} loving it and {string} refusing it")]
    public Task WhenIRecordACook(string lovedBy, string refusedBy) =>
        screens.CookLog.RecordCookAsync(lovedBy, refusedBy);

    [When("I save the cook form with {string} loving it and {string} refusing it")]
    public Task WhenISaveTheForm(string lovedBy, string refusedBy) =>
        screens.CookLog.SaveVerdictsAsync(lovedBy, refusedBy);

    [When("I open the cook form")]
    public Task WhenIOpenTheCookForm() => screens.CookLog.OpenFormAsync();

    [Then("the cook form has a verdict row for {string}")]
    public Task ThenTheFormHasARowFor(string eater) =>
        screens.CookLog.ShouldHaveARowForAsync(eater);

    [When("I close the cook form")]
    public Task WhenICloseTheCookForm() => screens.CookLog.CloseFormAsync();

    [Then("the recipe says it was cooked once, today")]
    public Task ThenTheRecipeSaysCookedOnce() => screens.CookLog.ShouldSayCookedOnceTodayAsync();

    [Then("the recipe shows that {string} gave the verdict {string}")]
    public Task ThenTheRecipeShowsTheVerdict(string eater, string verdict) =>
        screens.CookLog.ShouldShowTheLatestVerdictAsync(eater, verdict);

    [Then("the recipe list says {string} was cooked today")]
    public Task ThenTheListSaysCookedToday(string title) =>
        screens.CookLog.ShouldShowOnTheListAsync(title);
}
