using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class WeightViewSteps(AppScreens screens, RecipeSeeder recipes)
{
    [Given(
        "my household has a recipe {string} for {int} servings with {string}, {string} and {string}"
    )]
    public Task GivenARecipeToWeigh(
        string title,
        int servings,
        string flour,
        string butter,
        string unweighable
    ) => recipes.AddWeighableAsync(title, servings, flour, butter, unweighable);

    [When("I choose the units {string}")]
    public Task WhenIChooseTheUnits(string label) => screens.WeightView.ChooseUnitsAsync(label);

    [When("I choose the weight unit {string}")]
    public Task WhenIChooseTheWeightUnit(string label) =>
        screens.WeightView.ChooseWeightUnitAsync(label);

    [Then("the ingredient {string} shows {string} and says it is an estimate")]
    public Task ThenTheIngredientIsAnEstimate(string ingredient, string amount) =>
        screens.WeightView.ShouldShowAsync(ingredient, amount, estimate: true);

    [Then("the ingredient {string} shows {string} with no estimate mark")]
    public Task ThenTheIngredientIsNotAnEstimate(string ingredient, string amount) =>
        screens.WeightView.ShouldShowAsync(ingredient, amount, estimate: false);

    [Then("I am told that {string} marks an estimate from USDA average weights")]
    public Task ThenIAmToldWhatTheMarkMeans(string mark) =>
        screens.WeightView.ShouldExplainAsync(
            $"{mark} marks an estimate from USDA average weights."
        );
}
