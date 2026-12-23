using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class WhatCanIMakeSteps(AppScreens screens, RecipeSeeder recipes)
{
    [Given("my household has a recipe {string} with the lines:")]
    public Task GivenARecipeWithTheLines(string title, DataTable lines) =>
        recipes.AddAsync(title, lines.Rows.Select(r => ("Ingredients", r["line"])));

    [Then("the recipe says {string}")]
    public Task ThenTheRecipeSays(string words) => screens.Recipes.ShouldSayFitAsync(words);

    [Then("the line {string} is marked {string}")]
    public Task ThenTheLineIsMarked(string line, string mark) =>
        screens.Recipes.LineShouldBeMarkedAsync(line, mark);

    [Then("the line {string} says {string}")]
    public Task ThenTheLineSays(string line, string how) =>
        screens.Recipes.LineShouldSayAsync(line, how);

    [Then("the line {string} has no mark")]
    public Task ThenTheLineHasNoMark(string line) =>
        screens.Recipes.LineShouldHaveNoMarkAsync(line);

    [Then("the shopping list has only {string}")]
    public Task ThenTheShoppingListHasOnly(string foodId) =>
        screens.Shopping.ShouldHaveOnlyAsync(foodId);

    [When("I order my recipes by fewest to buy")]
    public Task WhenIOrderByFewestToBuy() => screens.Recipes.OrderByFewestToBuyAsync();

    [Then("the recipes are listed with their words:")]
    public Task ThenTheRecipesAreListed(DataTable recipes) =>
        screens.Recipes.ShouldListInOrderAsync(recipes.Rows.Select(r => (r["title"], r["words"])));

    [Then("the recipe list says {string}")]
    public Task ThenTheRecipeListSays(string sentence) =>
        screens.Recipes.ShouldSayStatusAsync(sentence);
}
