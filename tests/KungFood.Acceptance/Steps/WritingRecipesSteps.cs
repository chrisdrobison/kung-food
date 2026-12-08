using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class WritingRecipesSteps(AppScreens screens)
{
    [When("I start a new recipe titled {string}")]
    public Task WhenIStartANewRecipe(string title) => screens.Editor.StartNewAsync(title);

    [When("I type the ingredient {string} into line {int} of ingredient group {int}")]
    public Task WhenITypeTheIngredient(string text, int line, int group) =>
        screens.Editor.TypeIngredientAsync(group, line, text);

    [Then(
        "the line shows the quantity {string}, the unit {string}, the food {string} and the note {string}"
    )]
    public Task ThenTheLineShowsTheParts(string quantity, string unit, string food, string note) =>
        screens.Editor.ShouldShowPartsAsync(quantity, unit, food, note);

    [When("I add an ingredient group named {string}")]
    public Task WhenIAddAnIngredientGroup(string name) =>
        screens.Editor.AddIngredientGroupAsync(name);

    [When("I type the step {string} into step {int}")]
    public Task WhenITypeTheStep(string text, int step) => screens.Editor.TypeStepAsync(step, text);

    [When("I save the recipe")]
    public Task WhenISaveTheRecipe() => screens.Editor.SaveAsync();

    [Then(
        "I see the recipe {string} with the ingredients {string} and {string} and the step {string}"
    )]
    public Task ThenISeeTheRecipe(string title, string first, string second, string step) =>
        screens.Editor.ShouldShowRecipeAsync(title, first, second, step);

    [When("I edit the recipe")]
    public Task WhenIEditTheRecipe() => screens.Editor.OpenEditorAsync();

    [Then("the editor shows an ingredient group named {string}")]
    public Task ThenTheEditorShowsAGroup(string name) =>
        screens.Editor.ShouldShowIngredientGroupNamedAsync(name);

    [When("I change the title to {string}")]
    public Task WhenIChangeTheTitle(string title) => screens.Editor.ChangeTitleAsync(title);

    [Then("the editor says the title is missing")]
    public Task ThenTheEditorSaysTheTitleIsMissing() =>
        screens.Editor.ShouldSayTheTitleIsMissingAsync();
}
