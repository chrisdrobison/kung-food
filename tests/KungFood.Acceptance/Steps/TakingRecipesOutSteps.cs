using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class TakingRecipesOutSteps(AppScreens screens)
{
    [When("I open my account")]
    public Task WhenIOpenMyAccount() => screens.Export.OpenYourAccountAsync();

    [When("I download the recipe")]
    public Task WhenIDownloadTheRecipe() => screens.Export.DownloadRecipeAsync();

    [When("I download everything")]
    public Task WhenIDownloadEverything() => screens.Export.DownloadEverythingAsync();

    [Then("the file is named {string}")]
    public Task ThenTheFileIsNamed(string name) => screens.Export.ShouldBeNamedAsync(name);

    [Then("the file is a schema.org recipe named {string} with the ingredient {string}")]
    public Task ThenTheFileIsARecipe(string title, string ingredient) =>
        screens.Export.ShouldBeARecipeAsync(title, ingredient);

    [Then("the zip is named for today")]
    public Task ThenTheZipIsNamedForToday() => screens.Export.ShouldBeNamedForTodayAsync();

    [Then("the zip holds the recipe {string} and a manifest counting {int} recipe")]
    public Task ThenTheZipHolds(string title, int recipes) =>
        screens.Export.ShouldHoldTheRecipeAsync(title, recipes);
}
