using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class FollowingThePlanInACalendarSteps(AppScreens screens)
{
    [When("I turn on the calendar feed")]
    public Task WhenITurnOnTheFeed() => screens.CalendarFeed.TurnOnAsync();

    [When("I turn the calendar feed off")]
    public Task WhenITurnTheFeedOff() => screens.CalendarFeed.TurnOffAsync();

    [Then("the calendar feed shows its address and says it is shown once")]
    public Task ThenTheFeedShowsItsAddress() =>
        screens.CalendarFeed.ShouldShowTheAddressOnceAsync();

    [Then("fetching the calendar address gives a calendar with the meal {string}")]
    public Task ThenFetchingGivesTheMeal(string title) =>
        screens.CalendarFeed.ShouldGiveACalendarWithTheMealAsync(title);

    [Then("the calendar feed is off")]
    public Task ThenTheFeedIsOff() => screens.CalendarFeed.ShouldBeOffAsync();

    [Then("fetching the calendar address finds nothing")]
    public Task ThenFetchingFindsNothing() =>
        screens.CalendarFeed.ShouldFindNothingAtTheAddressAsync();
}
