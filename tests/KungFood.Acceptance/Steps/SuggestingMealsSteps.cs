using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class SuggestingMealsSteps(AppScreens screens)
{
    [When("I ask for suggested meals for the empty days")]
    public Task WhenIAskForSuggestedMeals() => screens.Plan.SuggestMealsAsync();

    [When(
        "I ask for suggested meals for the empty days, without {string} today and within {int} minutes"
    )]
    public Task WhenIAskWithoutAndWithin(string eater, int minutes) =>
        screens.Plan.SuggestMealsForTodayWithoutAsync(eater, minutes);

    [Then("the suggestion for today says it is for {string}")]
    public Task ThenTheSuggestionSaysItIsFor(string words) =>
        screens.Plan.ShouldSayTodayWasSuggestedForAsync(words);

    [Then("today lists the meal {string} for {string} only")]
    public Task ThenTodayListsTheMealForOnly(string title, string eater) =>
        screens.Plan.ShouldListTodayForOnlyAsync(title, eater);

    [Then("the suggestion for today is {string}, because it says {string}")]
    public Task ThenTheSuggestionForToday(string title, string reason) =>
        screens.Plan.ShouldSuggestForTodayAsync(title, reason);

    [Then("the suggestions include {string}, because it says {string}")]
    public Task ThenTheSuggestionsInclude(string title, string reason) =>
        screens.Plan.ShouldSuggestAsync(title, reason);

    [Then("the plan lists the meal {string}")]
    public Task ThenThePlanListsTheMeal(string title) => screens.Plan.ShouldListMealAsync(title);

    [When("I ask for suggested meals for the first {int} days with {int} leftovers night")]
    public Task WhenIAskForTheFirstDays(int days, int leftovers) =>
        screens.Plan.SuggestMealsForTheFirstDaysAsync(days, leftovers);

    [Then("the suggestions have {int} meals and {int} leftovers night")]
    public Task ThenTheSuggestionsHave(int meals, int leftovers) =>
        screens.Plan.ShouldSuggestMealsAndLeftoversAsync(meals, leftovers);

    [When("I keep the first suggested meal")]
    public Task WhenIKeepTheFirstSuggestedMeal() => screens.Plan.KeepTheFirstSuggestionAsync();

    [When("I ask for other suggestions")]
    public Task WhenIAskForOtherSuggestions() => screens.Plan.AskForOtherSuggestionsAsync();

    [Then("the kept meal is still suggested")]
    public Task ThenTheKeptMealIsStillSuggested() =>
        screens.Plan.ShouldStillSuggestTheKeptMealAsync();

    [Then("the other suggested meal is a different one")]
    public Task ThenTheOtherMealIsDifferent() =>
        screens.Plan.ShouldSuggestADifferentOtherMealAsync();

    [Then("the plan lists the kept meal")]
    public Task ThenThePlanListsTheKeptMeal() => screens.Plan.ShouldListTheKeptMealAsync();

    [Then("the plan lists {int} leftovers meal")]
    public Task ThenThePlanListsLeftovers(int count) =>
        screens.Plan.ShouldListLeftoversMealsAsync(count);

    [When("I add the suggested meals to my plan")]
    public Task WhenIAddTheSuggestedMeals() => screens.Plan.AddTheSuggestedMealsAsync();

    [Then("today lists the meal {string} for everyone")]
    public Task ThenTodayListsTheMeal(string title) =>
        screens.Plan.ShouldListTodayForEveryoneAsync(title);
}
