using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ImportingRecipesSteps(AppScreens screens, ScenarioRecipeSite site)
{
    private const string LentilStew =
        "Smoky Lentil Stew\n\nIngredients\n1½ cups brown lentils, rinsed\n2 tbsp olive oil\n1 onion, diced\n\n"
        + "Method\n1. Heat the oil in a pot.\n2. Add the onion and the lentils, cover with water and simmer for 25 minutes.";

    private const string NoHeadings =
        "Quick Flatbread\nMix two cups of flour with a cup of yogurt and a pinch of salt. Rest it, roll it out and fry it.";

    [Given("a recipe site publishes the page {string}")]
    public Task GivenARecipeSitePublishes(string page) => site.PublishAsync(page);

    [Given("a recipe site that refuses robots publishes the page {string}")]
    public Task GivenARecipeSiteRefusingRobotsPublishes(string page) =>
        site.PublishAsync(page, refusingRobots: true);

    [Given("I have the bookmark from the import page and the recipe page is open in my browser")]
    public async Task GivenTheRecipePageIsOpen()
    {
        await screens.ImportBookmark.TakeTheBookmarkAsync();
        await screens.ImportBookmark.OpenThePageAsync(site.Recipe);
    }

    [When("I press the bookmark on the recipe page")]
    public Task WhenIPressTheBookmark() => screens.ImportBookmark.PressAsync();

    [Then("a new tab asks whether to import this page")]
    public Task ThenANewTabAsks() => screens.ImportBookmark.ShouldAskToImportAsync();

    [When("I import the open page")]
    public Task WhenIImportTheOpenPage() => screens.ImportBookmark.ImportTheOpenPageAsync();

    [Given("a recipe site publishes the page {string} with a photo")]
    public Task GivenARecipeSitePublishesWithAPhoto(string page) =>
        site.PublishAsync(page, withPhoto: true);

    [Then("the photo copied from the page is shown with {string} ticked")]
    public Task ThenThePagePhotoIsShown(string label) =>
        screens.Import.ShouldShowThePagePhotoTickedAsync(label);

    [When("I untick {string}")]
    public Task WhenIUntick(string label) => screens.Import.UntickPhotoAsync(label);

    [Then("the recipe {string} shows its photo from our own storage")]
    public Task ThenTheRecipeShowsItsOwnPhoto(string title) =>
        screens.Photo.ShouldShowItsPhotoFromOurStorageAsync(title);

    [Then("the recipe {string} has no photo")]
    public Task ThenTheRecipeHasNoPhoto(string title) =>
        screens.Photo.ShouldHaveNoPhotoAsync(title);

    [When("I choose to import a recipe from a web address")]
    public Task WhenIChooseToImport() => screens.Import.StartAsync();

    [When("I paste the address of the recipe page")]
    public Task WhenIPasteTheAddress() => screens.Import.ImportAsync(site.Recipe);

    [When("I choose to import a recipe from pasted text")]
    public async Task WhenIChooseToImportPastedText()
    {
        await screens.Import.StartAsync();
        await screens.Import.ChoosePastedTextAsync();
    }

    [When("I paste the text of a lentil stew recipe")]
    public Task WhenIPasteTheStew() => screens.Import.ImportTextAsync(LentilStew);

    [When("I paste a recipe with no headings")]
    public Task WhenIPasteNoHeadings() => screens.Import.ImportTextAsync(NoHeadings);

    [When("I choose to import a recipe from a file")]
    public async Task WhenIChooseToImportAFile()
    {
        await screens.Import.StartAsync();
        await screens.Import.ChooseFileAsync();
    }

    [When("I upload a PDF of a lentil stew recipe named {string}")]
    public Task WhenIUploadAPdf(string name) =>
        screens.Import.ImportFileAsync(name, RecipeFile.LentilStewPdf());

    [When("I upload a scanned PDF named {string}")]
    public Task WhenIUploadAScan(string name) =>
        screens.Import.ImportFileAsync(name, RecipeFile.ScannedPdf());

    [When("I upload a PDF of a cookbook with three recipes named {string}")]
    public Task WhenIUploadACookbook(string name) =>
        screens.Import.ImportFileAsync(name, RecipeFile.CookbookPdf());

    [When("I upload a Paprika file with three recipes named {string}")]
    public Task WhenIUploadAPaprikaFile(string name) =>
        screens.Import.ImportFileAsync(name, PaprikaFile.Library(), "application/octet-stream");

    [When("I tick the recipe {string} and import it")]
    public Task WhenITickOneAndImport(string title) => screens.Import.ChooseRecipesAsync(title);

    [Then("the tags {string} and {string} are offered on the draft")]
    public Task ThenTheTagsAreOffered(string first, string second) =>
        screens.Import.ShouldOfferTagsAsync(first, second);

    [Then("the photo from the file is shown with {string} ticked")]
    public Task ThenTheFilePhotoIsShown(string label) =>
        screens.Import.ShouldShowThePagePhotoTickedAsync(label);

    [Then("I am told the file holds {int} recipes")]
    public Task ThenTheFileHolds(int count) => screens.Import.ShouldOfferAChoiceOfAsync(count);

    [When("I tick the recipes {string} and {string} and import them")]
    public Task WhenITickAndImport(string first, string second) =>
        screens.Import.ChooseRecipesAsync(first, second);

    [When("I open the import screen")]
    public Task WhenIOpenTheImportScreen() => screens.Import.OpenTheImportScreenAsync();

    [Then("the queue lists {string} and {string} under {string}, each ready to review")]
    public Task ThenTheQueueLists(string first, string second, string document) =>
        screens.Import.ShouldQueueUnderAsync(document, first, second);

    [When("I open {string} from the queue")]
    public Task WhenIOpenFromTheQueue(string name) => screens.Import.OpenFromTheQueueAsync(name);

    [Then("I am told that scans and photos are read by an AI model and the file is sent to it")]
    public Task ThenTheFileHintSaysAiReadsScans() =>
        screens.Import.ShouldSayScansAreReadByAiAsync();

    [Then("the text from the file is beside the draft")]
    public Task ThenTheFileTextIsBeside() =>
        screens.Import.ShouldShowTheFileTextAsync("Smoky Lentil Stew");

    [Then("I see the recipe {string} imported from the file {string}")]
    public Task ThenISeeTheRecipeFromTheFile(string title, string name) =>
        screens.Import.ShouldShowRecipeFromFileAsync(title, name);

    [Then("the pasted text is beside the draft")]
    public Task ThenThePastedTextIsBeside() =>
        screens.Import.ShouldShowThePastedTextAsync("Smoky Lentil Stew");

    [Then("I see the recipe {string} imported from pasted text")]
    public Task ThenISeeTheRecipeFromPastedText(string title) =>
        screens.Import.ShouldShowRecipeFromPastedTextAsync(title);

    [Then("I am told the text could not be split and the pasted text is shown beside the editor")]
    public async Task ThenTheTextCouldNotBeSplit()
    {
        await screens.Import.ShouldExplainTheTextCouldNotBeSplitAsync();
        await screens.Import.ShouldShowThePastedTextAsync("Mix two cups of flour");
    }

    [Then("the title is {string}")]
    public Task ThenTheTitleIs(string title) => screens.Import.ShouldHaveTitleAsync(title);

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

    [When("I choose to delete the recipe")]
    public Task WhenIChooseToDelete() => screens.Import.ChooseDeleteAsync();

    [Then("I am told this deletes the recipe, its history and the saved copy of the page")]
    public Task ThenIAmToldWhatIsDeleted() =>
        screens.Import.ShouldWarnAsync(
            "The recipe, its history and the saved copy of the page are deleted for good."
        );

    [Then("I am told the recipe was edited once")]
    public Task ThenIAmToldTheRecipeWasEdited() =>
        screens.Import.ShouldWarnAsync("its history (1 edit)");

    [When("I confirm deleting the recipe")]
    public Task WhenIConfirmDeleting() => screens.Import.ConfirmDeletingAsync();

    [When("I cancel deleting the recipe")]
    public Task WhenICancelDeleting() => screens.Import.CancelDeletingAsync();

    [Then("I am told the recipe was deleted and there are no recipes yet")]
    public Task ThenTheRecipeWasDeleted() => screens.Import.ShouldShowDeletedNoticeAsync();

    [When("I reopen the import")]
    public Task WhenIReopenTheImport() => screens.Import.ReopenAsync();

    [Then("the import says the recipe was deleted and offers to import again")]
    public Task ThenTheImportSaysRecipeDeleted() => screens.Import.ShouldSayRecipeDeletedAsync();

    [When("I paste the address of the recipe page with a tracking parameter")]
    public Task WhenIPasteTheAddressWithTracking() =>
        screens.Import.ImportAsync(new Uri($"{site.Recipe.AbsoluteUri}?utm_source=newsletter"));

    [Then("I am not told that I already have the recipe")]
    public Task ThenIAmNotToldIHaveIt() => screens.Import.ShouldNotWarnOfADuplicateAsync();

    [Then(
        "the draft's yield is {string} {string} with prep {int}, cook {int} and total {int} minutes"
    )]
    public Task ThenTheDraftHasFacts(string amount, string unit, int prep, int cook, int total) =>
        screens.Import.ShouldPrefillTheFactsAsync(amount, unit, prep, cook, total);

    [Then("the recipe shows the yield {string} and the times {string}, {string} and {string}")]
    public async Task ThenTheRecipeShowsTheFacts(
        string yield,
        string prep,
        string cook,
        string total
    )
    {
        await screens.Import.ShouldShowTheFactAsync("yield", yield);
        await screens.Import.ShouldShowTheFactAsync("prep", prep);
        await screens.Import.ShouldShowTheFactAsync("cook", cook);
        await screens.Import.ShouldShowTheFactAsync("total", total);
    }

    [Then("the recipe shows the yield {string}")]
    public Task ThenTheRecipeShowsTheYield(string yield) =>
        screens.Import.ShouldShowTheFactAsync("yield", yield);

    [Then("the amount of {string} is {string}")]
    public Task ThenTheAmountOfIs(string food, string amount) =>
        screens.Import.ShouldShowTheAmountOfAsync(food, amount);

    [When("I set the servings to {int}")]
    public Task WhenISetTheServings(int servings) => screens.Import.SetTheServingsAsync(servings);

    [Then("I am told that I already have this recipe from the same page")]
    public Task ThenIAmToldIHaveIt() => screens.Import.ShouldWarnOfADuplicateAsync();

    [When("I open the existing recipe {string} from the notice")]
    public Task WhenIOpenTheExisting(string title) =>
        screens.Import.OpenTheExistingRecipeAsync(title);

    [Then("the list has {int} recipe(s) titled {string}")]
    public Task ThenTheListHas(int count, string title) =>
        screens.Recipes.ShouldListAsync(count, title);
}
