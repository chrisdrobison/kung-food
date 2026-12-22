using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ConnectingClaudeSteps(AppScreens screens)
{
    [When("I make an access token named {string}")]
    public Task WhenIMakeAToken(string name) => screens.ConnectClaude.MakeTokenAsync(name);

    [When("I make an access token named {string} that can change the shopping list")]
    public Task WhenIMakeAChangingToken(string name) =>
        screens.ConnectClaude.MakeTokenAsync(name, canChangeTheShoppingList: true);

    [When("I make an access token named {string} that can change the meal plan")]
    public Task WhenIMakeAPlanningToken(string name) =>
        screens.ConnectClaude.MakeTokenAsync(name, canChangeTheMealPlan: true);

    [When("I make an access token named {string} that can add and change recipes")]
    public Task WhenIMakeARecipeToken(string name) =>
        screens.ConnectClaude.MakeTokenAsync(name, canChangeRecipes: true);

    [When("I make an access token named {string} that can log what I cook")]
    public Task WhenIMakeACookLogToken(string name) =>
        screens.ConnectClaude.MakeTokenAsync(name, canChangeTheCookLog: true);

    [When(
        "I ask the MCP server with the token to log that I cooked {string} today with {string} loving it"
    )]
    public Task WhenIAskToLogACook(string title, string eater) =>
        screens.ConnectClaude.LogCookWithTheTokenAsync(title, eater, "Loved");

    [When(
        "I ask the MCP server with the token to save the recipe {string} with the ingredient {string} and the step {string}"
    )]
    public Task WhenIAskToSaveARecipe(string title, string ingredient, string step) =>
        screens.ConnectClaude.SaveRecipeWithTheTokenAsync(title, ingredient, step);

    [Then("I see {int} recipe titled {string}")]
    public Task ThenISeeTheRecipeInTheList(int count, string title) =>
        screens.Recipes.ShouldListAsync(count, title);

    [Then("the recipe says it was saved by an assistant with the token {string}")]
    public Task ThenTheRecipeSaysAnAssistantSavedIt(string tokenName) =>
        screens.ConnectClaude.ShouldShowTheAssistantSourceAsync(tokenName);

    [When("I ask the MCP server with the token to plan {string} on a Wednesday of next week")]
    public Task WhenIAskToPlan(string title) =>
        screens.ConnectClaude.AddToNextWeeksPlanWithTheTokenAsync(title);

    [When("I ask the MCP server with the token to add {string} to the shopping list")]
    public Task WhenIAskToAdd(string text) =>
        screens.ConnectClaude.AddToTheShoppingListWithTheTokenAsync(text);

    [When("I revoke the access token {string}")]
    public Task WhenIRevokeTheToken(string name) => screens.ConnectClaude.RevokeTokenAsync(name);

    [Then("the token is shown once with the server address and the Claude Code command")]
    public Task ThenTheTokenIsShownOnce() => screens.ConnectClaude.ShouldShowTheTokenOnceAsync();

    [Then("asking the MCP server for its tools with the token lists {int} tools")]
    public Task ThenTheToolsAreListed(int count) =>
        screens.ConnectClaude.ShouldListToolsWithTheTokenAsync(count);

    [Then("asking the MCP server for its tools without a token is refused")]
    public Task ThenNoTokenIsRefused() => screens.ConnectClaude.ShouldRefuseWithoutATokenAsync();

    [Then("asking the MCP server for its tools with the token is refused")]
    public Task ThenTheTokenIsRefused() => screens.ConnectClaude.ShouldRefuseTheTokenAsync();
}
