using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class RecipePhotosSteps(AppScreens screens)
{
    [When("I choose the photo {string} for the recipe")]
    public Task WhenIChooseThePhoto(string name) => screens.Photo.ChoosePhotoAsync(name);

    [When("I choose the photo {string} stored sideways for the recipe")]
    public Task WhenIChooseThePhotoStoredSideways(string name) =>
        screens.Photo.ChooseSidewaysAsync(name);

    [When("I rotate the held photo left once and use it")]
    public Task WhenIRotateTheHeldPhotoLeft() => screens.Photo.RotateLeftAndUseAsync();

    [Then("the photo of {string} is {int} wide and {int} high")]
    public Task ThenThePhotoIsThisSize(string title, int width, int height) =>
        screens.Photo.ShouldReportASizeAsync(title, width, height);

    [Then("the editor says the photo is not saved yet")]
    public Task ThenTheEditorSaysThePhotoIsNotSavedYet() =>
        screens.Photo.ShouldSayItIsNotSavedYetAsync();

    [When("I leave the editor without saving")]
    public Task WhenILeaveTheEditorWithoutSaving() => screens.Photo.LeaveWithoutSavingAsync();

    [When("I save the recipe and wait for it to open")]
    public Task WhenISaveAndWait() => screens.Photo.SaveAndWaitForTheRecipeAsync();

    [Then("the recipe shows its photo")]
    public Task ThenTheRecipeShowsItsPhoto() => screens.Photo.ShouldShowItsPhotoAsync();

    [Then("the recipe {string} shows a thumbnail in the list")]
    public Task ThenTheListShowsAThumbnail(string title) =>
        screens.Photo.ShouldShowAThumbnailInTheListAsync(title);

    [When("I remove the photo")]
    public Task WhenIRemoveThePhoto() => screens.Photo.MarkForRemovalAsync();

    [Then("the recipe {string} has no photo and no way to add one while reading")]
    public Task ThenTheRecipeHasNoPhoto(string title) =>
        screens.Photo.ShouldHaveNoneAndNoWayToAddOneAsync(title);
}
