using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class SharingACookbookSteps(AppScreens screens, SecondDevice second)
{
    private string _link = "";

    [When("I make a link to share this cookbook")]
    public async Task WhenIMakeALink() => _link = await screens.CookbookSharing.MakeALinkAsync();

    [When("I make a link to share this cookbook to edit")]
    public async Task WhenIMakeALinkToEdit() =>
        _link = await screens.CookbookSharing.MakeALinkAsync("Edit");

    [When("I make a link to share this cookbook to comment")]
    public async Task WhenIMakeALinkToComment() =>
        _link = await screens.CookbookSharing.MakeALinkAsync("Comment");

    [When("{string} changes the first ingredient to {string} on the second device")]
    public async Task WhenTheyChangeTheIngredient(string person, string text)
    {
        await second.Screens.CookbookSharing.StartEditingAsync();
        await second.Screens.Editor.ReplaceIngredientAsync(1, 1, text);
        await second.Screens.CookbookSharing.SaveTheEditAsync();
    }

    [Given("{string} is signed in on a second device")]
    public Task GivenSignedInOnASecondDevice(string name) => second.SignInWithGoogleAsync(name);

    [When("{string} opens the link on the second device")]
    public Task WhenTheyOpenTheLink(string person) =>
        second.Screens.CookbookSharing.OpenAsync(_link);

    [When("{string} adds the cookbook to {string} on the second device")]
    public Task WhenTheyAddIt(string person, string household) =>
        second.Screens.CookbookSharing.AddToMyHouseholdAsync(household);

    [Then("{string} on the second device sees the cookbook {string} from {string}")]
    public Task ThenTheySee(string person, string name, string household) =>
        second.Screens.CookbookSharing.ShouldShowTheCookbookFromAsync(name, household);

    [Then("{string} on the second device sees the recipe {string} in it")]
    public Task ThenTheySeeTheRecipe(string person, string title) =>
        second.Screens.CookbookSharing.ShouldListAsync(title);

    [When("{string} reads the recipe {string} on the second device")]
    public Task WhenTheyReadIt(string person, string title) =>
        second.Screens.CookbookSharing.OpenTheRecipeAsync(title);

    [Then("{string} on the second device sees the recipe is from {string}")]
    public Task ThenTheySeeFrom(string person, string household) =>
        second.Screens.CookbookSharing.ShouldShowTheRecipeFromAsync(household);

    [When("{string} saves a copy of the recipe on the second device")]
    public Task WhenTheySaveACopy(string person) => second.Screens.CookbookSharing.SaveACopyAsync();

    [Then("{string} on the second device sees the recipe {string} is copied from {string}")]
    public Task ThenTheySeeCopiedFrom(string person, string title, string household) =>
        second.Screens.CookbookSharing.ShouldShowTheCopyFromAsync(title, household);
}
