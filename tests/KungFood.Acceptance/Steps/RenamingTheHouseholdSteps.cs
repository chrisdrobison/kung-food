using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class RenamingTheHouseholdSteps(
    AppScreens screens,
    SecondDevice second,
    Device device
)
{
    [Given("{string} has joined my household on a second device")]
    public async Task GivenSomeoneHasJoined(string name)
    {
        await second.StartAsync();
        await second.Screens.SignIn.OpenAsync();
        await second.Screens.SignIn.ContinueWithGoogleAsync();
        await second.Screens.Google.ChooseAccountAsync(
            $"google-{Guid.NewGuid():N}@example.com",
            name
        );
        await second.Screens.Account.ShouldShowSignedInAsAsync(name);
        await MemberJoiner.JoinAsync(device, second.Device);
    }

    [When("I rename my household to {string}")]
    public Task WhenIRename(string name) => screens.Household.RenameAsync(name);

    [Then("my account shows the household as {string}")]
    public Task ThenMyAccountShows(string name) => screens.Household.ShouldNameAsync(name);

    [Then("{string} on the second device is a member of the household {string}")]
    public Task ThenTheyAreAMember(string person, string name) =>
        MemberJoiner.ShouldBelongToAsync(second.Device, name);
}
