using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class InvitingSomeoneIntoTheHouseholdSteps(AppScreens screens, SecondDevice second)
{
    private string _link = "";

    [When("I make an invitation link")]
    public async Task WhenIMakeAnInvitationLink() =>
        _link = await screens.Invitations.MakeALinkAsync();

    [Then("my invitation link is in the list from {string}")]
    public Task ThenItIsListed(string name) => screens.Invitations.ShouldListALinkFromAsync(name);

    [When("{string} opens the invitation link on the second device")]
    public async Task WhenTheyOpenTheLink(string person)
    {
        await second.StartAsync();
        await second.Screens.Invitations.OpenAsync(_link);
    }

    [When("{string} creates an account with a password on the second device")]
    public async Task WhenTheyCreateAnAccount(string person)
    {
        await second.Screens.Invitations.ChooseToCreateAnAccountAsync();
        await second.Screens.Register.CreateAccountWithPasswordAsync(
            $"alex-{Guid.NewGuid():N}@example.com",
            person,
            $"pw-{Guid.NewGuid():N}"
        );
    }

    [Then("{string} is taken to the recipes on the second device")]
    public Task ThenTheyAreOnTheRecipes(string person) =>
        second.Screens.Invitations.ShouldBeOnTheRecipesAsync();
}
