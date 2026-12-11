using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class WarningOfFoodsOnThePlanSteps(AppScreens screens)
{
    [Then("the meal {string} warns {string}")]
    public Task ThenTheMealWarns(string title, string warning) =>
        screens.Plan.ShouldWarnAsync(title, warning);

    [Then("the plan says its food warnings are not a promise of safety")]
    public Task ThenThePlanSaysTheLimits() => screens.Plan.ShouldSayTheWarningsAreNoPromiseAsync();

    [When("I edit the meal {string} so that {string} no longer eats it")]
    public Task WhenIEditTheMealWithout(string title, string eater) =>
        screens.Plan.TakeAnEaterOffAsync(title, eater);

    [Then("the meal {string} has no food warnings")]
    public Task ThenTheMealHasNoWarnings(string title) => screens.Plan.ShouldNotWarnAsync(title);
}
