using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ShoppingForARecipeSteps(AppScreens screens, RecipeSeeder recipes)
{
    [Given(
        "my household has a recipe {string} that needs {int} {string} of {string}, written {string}"
    )]
    public Task GivenARecipeThatNeeds(
        string title,
        int amount,
        string unit,
        string food,
        string text
    ) => recipes.AddMeasuredAsync(title, amount, unit, food, text);

    [When("I add the recipe to the shopping list")]
    public Task WhenIAddTheRecipeToTheShoppingList() => screens.Shopping.AddTheOpenRecipeAsync();

    [When("I open my shopping list")]
    public Task WhenIOpenMyShoppingList() => screens.Shopping.OpenAsync();

    [Then(
        "the shopping list has one item {string} reading {string} for the recipes {string} and {string}"
    )]
    public Task ThenTheShoppingListHasOneItem(
        string food,
        string amount,
        string first,
        string second
    ) => screens.Shopping.ShouldHaveOneItemAsync(food, amount, first, second);

    [When("I tick off {string} on the shopping list")]
    public Task WhenITickOff(string food) => screens.Shopping.TickAsync(food);

    [Then("{string} is ticked off on the shopping list")]
    public Task ThenItIsTickedOff(string food) => screens.Shopping.ShouldBeTickedAsync(food);

    [When("I tap the amount of {string} on the shopping list")]
    public Task WhenITapTheAmount(string food) => screens.Shopping.TapAsync(food, "amount");

    [When("I tap the right end of the row of {string} on the shopping list")]
    public Task WhenITapTheRightEnd(string food) => screens.Shopping.TapAsync(food, "right end");

    [Then("{string} is not ticked off on the shopping list")]
    public Task ThenItIsNotTickedOff(string food) => screens.Shopping.ShouldBeUncheckedAsync(food);
}
