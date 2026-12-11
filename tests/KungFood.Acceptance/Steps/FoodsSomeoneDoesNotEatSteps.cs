using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class FoodsSomeoneDoesNotEatSteps(AppScreens screens)
{
    [When("I mark {string} as allergic to the food {string}")]
    public Task WhenIMarkAsAllergic(string eater, string food) =>
        screens.EaterFoods.MarkAllergicAsync(eater, food);

    [Then("the recipe warns {string}")]
    public Task ThenTheRecipeWarns(string warning) => screens.Recipes.ShouldWarnAsync(warning);

    [Then("{string} is not suggested for today")]
    public async Task ThenIsNotSuggestedForToday(string title) =>
        await screens.Plan.ShouldNotSuggestForTodayAsync(title);

    [Then("the suggestions say that {int} recipe was left out")]
    public Task ThenTheSuggestionsSayLeftOut(int count) =>
        screens.Plan.ShouldSayLeftOutAsync(count);
}
