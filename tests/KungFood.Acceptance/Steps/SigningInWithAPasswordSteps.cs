using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class SigningInWithAPasswordSteps(AppScreens screens, Visitor visitor)
{
    [When("I create an account named {string} with a password")]
    public async Task WhenICreateAnAccountWithAPassword(string name)
    {
        visitor.Name = name;
        await screens.SignIn.ChooseToCreateAnAccountAsync();
        await screens.Register.CreateAccountWithPasswordAsync(
            visitor.Email,
            name,
            visitor.Password
        );
        await screens.Welcome.ChooseToLookAroundAsync();
    }

    [When("I sign in with my email and password")]
    public Task WhenISignInWithMyEmailAndPassword() =>
        screens.SignIn.SignInWithPasswordAsync(visitor.Email, visitor.Password);
}
