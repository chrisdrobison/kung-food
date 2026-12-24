using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class SigningInSteps(AppScreens screens, Visitor visitor)
{
    [Given("I am a new visitor to Kung Food")]
    public async Task GivenIAmANewVisitor()
    {
        await screens.SignIn.OpenAsync();
        await screens.SignIn.ShouldBeShownAsync();
    }

    [Given("{string} has created an account and is signed in")]
    public async Task GivenAPersonIsSignedIn(string name)
    {
        await GivenIAmANewVisitor();
        await WhenICreateAnAccount(name);
        await ThenIAmSignedInAs(name);
    }

    [When("I create an account named {string} with a passkey")]
    public async Task WhenICreateAnAccount(string name)
    {
        visitor.Name = name;
        await screens.SignIn.ChooseToCreateAnAccountAsync();
        await screens.Register.CreateAccountAsync(visitor.Email, name);
        await screens.Welcome.ChooseToLookAroundAsync();
    }

    [When("I sign out")]
    public Task WhenISignOut() => screens.Account.SignOutAsync();

    [When("I sign in with my passkey")]
    public Task WhenISignIn() => screens.SignIn.SignInWithPasskeyAsync();

    [Then("I am signed in as {string}")]
    public Task ThenIAmSignedInAs(string name) => screens.Account.ShouldShowSignedInAsAsync(name);

    [Then("I am on my household's home screen")]
    public Task ThenIAmOnTheHomeScreen() => screens.Home.ShouldBeShownAsync();

    [Then("I am asked to sign in")]
    public Task ThenIAmAskedToSignIn() => screens.SignIn.ShouldBeShownAsync();
}
