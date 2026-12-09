using KungFood.Acceptance.Screens;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class RecipePhotosSteps(AppScreens screens)
{
    [When("I add the photo {string} to the recipe")]
    public Task WhenIAddThePhoto(string name) => screens.Photo.AddAsync(name);

    [Then("the recipe shows its photo")]
    public Task ThenTheRecipeShowsItsPhoto() => screens.Photo.ShouldShowItsPhotoAsync();

    [Then("the recipe {string} shows a thumbnail in the list")]
    public Task ThenTheListShowsAThumbnail(string title) =>
        screens.Photo.ShouldShowAThumbnailInTheListAsync(title);

    [When("I remove the photo after confirming")]
    public Task WhenIRemoveThePhoto() => screens.Photo.RemoveAfterConfirmingAsync();

    [Then("the recipe has no photo and offers to add one")]
    public Task ThenTheRecipeHasNoPhoto() => screens.Photo.ShouldHaveNoneAndOfferToAddOneAsync();
}
