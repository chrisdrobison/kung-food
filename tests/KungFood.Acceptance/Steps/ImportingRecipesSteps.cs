using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ImportingRecipesSteps(AppScreens screens, ScenarioRecipeSite site)
{
    [Given("a recipe site publishes the page {string}")]
    public Task GivenARecipeSitePublishes(string page) => site.PublishAsync(page);

    [When("I choose to import a recipe from a web address")]
    public Task WhenIChooseToImport() => screens.Import.StartAsync();

    [When("I paste the address of the recipe page")]
    public Task WhenIPasteTheAddress() => screens.Import.ImportAsync(site.Recipe);

    [Then("a draft appears titled {string} with {int} ingredients and {int} steps")]
    public Task ThenADraftAppears(string title, int ingredients, int steps) =>
        screens.Import.ShouldShowDraftAsync(title, ingredients, steps);

    [Then("the link to the recipe page is beside the draft")]
    public Task ThenTheSourceLinkIsBeside() =>
        screens.Import.ShouldLinkToTheSourceBesideTheDraftAsync(site.Recipe);

    [Then("the ingredient line {string} is flagged and its original text is shown")]
    public Task ThenTheLineIsFlagged(string text) => screens.Import.ShouldFlagTheLineAsync(text);

    [When("I give the flagged line the quantity {string} and the food {string}")]
    public Task WhenIFillTheFlaggedLine(string quantity, string food) =>
        screens.Import.FillTheFlaggedLineAsync(quantity, food);

    [Then("no ingredient line is flagged")]
    public Task ThenNoLineIsFlagged() => screens.Import.ShouldNotFlagAnyLineAsync();

    [Then("I see the recipe {string} imported from the recipe site")]
    public Task ThenISeeTheImportedRecipe(string title) =>
        screens.Import.ShouldShowRecipeImportedFromAsync(title, site.Recipe);

    [When("I leave the import without saving")]
    public Task WhenILeaveWithoutSaving() => screens.Import.LeaveWithoutSavingAsync();

    [Then("I am told the import did not work because {string}")]
    public async Task ThenTheImportDidNotWork(string reason)
    {
        await screens.Import.ShouldSayTheImportDidNotWorkAsync();
        await screens.Import.ShouldSayItDidNotWorkAsync(reason);
    }

    [When("I try the import again")]
    public Task WhenITryAgain() => screens.Import.TryAgainAsync();

    [Then("I am told again that the import did not work")]
    public Task ThenTheImportFailsAgain() => screens.Import.ShouldSayTheImportDidNotWorkAsync();

    [When("I choose to undo the import")]
    public Task WhenIChooseToUndo() => screens.Import.ChooseUndoAsync();

    [Then("I am told this removes the recipe and the saved copy of the page")]
    public Task ThenIAmToldItRemovesTheRecipe() =>
        screens.Import.ShouldWarnAsync("This removes the recipe and the saved copy of the page.");

    [Then("I am told the recipe was edited once and the edit will be lost")]
    public Task ThenIAmToldTheEditWillBeLost() =>
        screens.Import.ShouldWarnAsync("edited once after it was imported");

    [When("I confirm removing the recipe")]
    public Task WhenIConfirmRemoving() => screens.Import.ConfirmRemovingAsync();

    [When("I cancel undoing the import")]
    public Task WhenICancelUndoing() => screens.Import.CancelUndoAsync();

    [Then("I am told the import was undone and there are no recipes yet")]
    public Task ThenTheImportWasUndone() => screens.Import.ShouldShowUndoneNoticeAsync();

    [When("I reopen the import")]
    public Task WhenIReopenTheImport() => screens.Import.ReopenAsync();

    [Then("the import says it was undone and offers to import again")]
    public Task ThenTheImportSaysUndone() => screens.Import.ShouldSayItWasUndoneAsync();

    [When("I paste the address of the recipe page with a tracking parameter")]
    public Task WhenIPasteTheAddressWithTracking() =>
        screens.Import.ImportAsync(new Uri($"{site.Recipe.AbsoluteUri}?utm_source=newsletter"));

    [Then("I am not told that I already have the recipe")]
    public Task ThenIAmNotToldIHaveIt() => screens.Import.ShouldNotWarnOfADuplicateAsync();

    [Then("I am told that I already have this recipe from the same page")]
    public Task ThenIAmToldIHaveIt() => screens.Import.ShouldWarnOfADuplicateAsync();

    [When("I open the existing recipe {string} from the notice")]
    public Task WhenIOpenTheExisting(string title) =>
        screens.Import.OpenTheExistingRecipeAsync(title);

    [Then("the list has {int} recipe(s) titled {string}")]
    public Task ThenTheListHas(int count, string title) =>
        screens.Recipes.ShouldListAsync(count, title);
}
