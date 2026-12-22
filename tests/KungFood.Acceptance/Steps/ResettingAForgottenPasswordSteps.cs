using KungFood.Acceptance.Screens;
using KungFood.Acceptance.Support;
using KungFood.StandIns;
using Reqnroll;

namespace KungFood.Acceptance.Steps;

[Binding]
public sealed class ResettingAForgottenPasswordSteps(AppScreens screens, Visitor visitor)
{
    [When("I ask for a link to reset my password")]
    public async Task WhenIAskForALink()
    {
        await screens.SignIn.ChooseForgotPasswordAsync();
        await screens.ForgotPassword.AskForALinkAsync(visitor.Email);
    }

    [Then("I am told to check my email")]
    public Task ThenIAmToldToCheckMyEmail() => screens.ForgotPassword.ShouldSayToCheckEmailAsync();

    [When("I open the link in the email")]
    public async Task WhenIOpenTheLink()
    {
        using var inbox = new MailpitInbox(AcceptanceRun.MailAddress);
        var mail = (await inbox.WaitForMailTo(visitor.Email)).Single();
        await screens.ResetPassword.OpenAsync(mail.FindFirstLink());
    }

    [When("I choose a new password")]
    public Task WhenIChooseANewPassword() =>
        screens.ResetPassword.ChooseNewPasswordAsync(visitor.NewPassword);

    [Then("I am told my password changed")]
    public Task ThenIAmToldMyPasswordChanged() => screens.SignIn.ShouldSayPasswordChangedAsync();

    [When("I sign in with my new password")]
    public Task WhenISignInWithMyNewPassword() =>
        screens.SignIn.SignInWithPasswordAsync(visitor.Email, visitor.NewPassword);
}
