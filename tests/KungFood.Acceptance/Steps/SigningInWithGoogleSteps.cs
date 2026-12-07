using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class SigningInWithGoogleSteps(AppScreens screens, Visitor visitor)
{
    [When("I continue with Google as {string}")]
    public async Task WhenIContinueWithGoogleAs(string name)
    {
        visitor.Name = name;
        await WhenIContinueWithGoogle();
    }

    [When("I continue with Google")]
    public async Task WhenIContinueWithGoogle()
    {
        await screens.SignIn.ContinueWithGoogleAsync();
        await screens.Google.ChooseAccountAsync(visitor.GoogleEmail, visitor.Name);
    }

    [When("I link my Google account")]
    public async Task WhenILinkMyGoogleAccount()
    {
        await screens.Account.OpenYourAccountAsync();
        await screens.YourAccount.LinkGoogleAsync();
        await screens.Google.ChooseAccountAsync(visitor.GoogleEmail, visitor.Name);
    }

    [Then("my account shows Google as linked")]
    public Task ThenMyAccountShowsGoogleAsLinked() =>
        screens.YourAccount.ShouldShowGoogleLinkedAsync();
}
