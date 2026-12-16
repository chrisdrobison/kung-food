using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class WeekAtAGlanceSteps(AppScreens screens)
{
    [Then("all seven days of the plan are in view and nothing scrolls sideways")]
    public Task ThenAllSevenDaysAreInView() =>
        screens.Plan.ShouldShowAllSevenDaysWithoutScrollingSidewaysAsync();

    [Then("the days of the plan are under each other and nothing scrolls sideways")]
    public Task ThenTheDaysAreUnderEachOther() =>
        screens.Plan.ShouldShowTheDaysUnderEachOtherAsync();
}
