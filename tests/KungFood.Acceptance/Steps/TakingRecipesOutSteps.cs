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

    [When("I bring in the downloaded zip")]
    public Task WhenIBringInTheZip() => screens.Export.BringInTheDownloadAsync(null);

    [When("I bring in the downloaded zip with the recipe renamed {string}")]
    public Task WhenIBringInTheZipRenamed(string title) =>
        screens.Export.BringInTheDownloadAsync(title);

    [Then("the archive summary says {int} recipes were added and {int} was already here")]
    public Task ThenTheSummarySaysNoneAdded(int added, int alreadyHere) =>
        screens.Export.ShouldSummariseAsync(
            $"{added} recipes added",
            $"{alreadyHere} already here"
        );

    [Then("the archive summary says {int} recipe was added and {int} was already here")]
    public Task ThenTheSummarySaysOneAdded(int added, int alreadyHere) =>
        screens.Export.ShouldSummariseAsync($"{added} recipe added", $"{alreadyHere} already here");
}
