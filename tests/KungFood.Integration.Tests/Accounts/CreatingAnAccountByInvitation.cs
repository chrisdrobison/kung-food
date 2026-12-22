using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Integration.Tests.Admin;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Accounts;

/// <summary>The sign-up mode and invitation check on each way of creating an account.</summary>
[NotInParallel]
public class CreatingAnAccountByInvitation
{
    private const string Hash = "a-password-hash";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [After(Test)]
    public Task ReopenSignUpsAsync() => App.SetSignUpModeAsync(SignUpMode.Open);

    [Test]
    [Arguments(Way.Password)]
    [Arguments(Way.Passkey)]
    [Arguments(Way.Google)]
    public async Task An_invite_only_server_refuses_an_account_with_no_invitation_and_keeps_nothing(
        Way way
    )
    {
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly);
        var email = CreateEmail();

        var created = await CreateAsync(way, email, null);

        await Assert.That(created.Result.HasError<SignUpsClosed>()).IsTrue();
        await Assert.That(await IsEmailInUseAsync(email)).IsFalse();
    }

    [Test]
    [Arguments(Way.Password, SignUpMode.InviteOnly)]
    [Arguments(Way.Passkey, SignUpMode.InviteOnly)]
    [Arguments(Way.Google, SignUpMode.InviteOnly)]
    [Arguments(Way.Password, SignUpMode.Open)]
    [Arguments(Way.Passkey, SignUpMode.Open)]
    [Arguments(Way.Google, SignUpMode.Open)]
    public async Task An_account_made_with_an_invitation_joins_that_household_as_a_member_owns_none_and_uses_the_invitation(
        Way way,
        SignUpMode mode
    )
    {
        var owner = await RegisteredAccount.RegisterAsync(App, "Ana");
        var invitation = await owner.InviteAsync(App);
        var second = await RegisteredAccount.RegisterAsync(App, "Ben");
        await App.SetSignUpModeAsync(mode);

        var created = await CreateAsync(way, CreateEmail(), invitation.Token);

        var households = (
            await App.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(created.Id))
        ).Value;
        var open = (
            await App.Send<Result<IReadOnlyList<Invitation>>>(new ListInvitations(owner.Caller))
        ).Value;
        var usedAgain = await App.Send<Result<Household>>(
            new AcceptInvitation(second.AccountId, invitation.Token)
        );
        await Assert.That(created.Result.IsSuccess).IsTrue();
        await Assert.That(households.Select(h => h.Id)).IsEquivalentTo([owner.Caller.HouseholdId]);
        await Assert
            .That(households.Single().Members.Single(m => m.AccountId == created.Id).Role)
            .IsEqualTo(HouseholdRole.Member);
        await Assert.That(open).IsEmpty();
        await Assert.That(usedAgain.HasError<InvitationNotUsable>()).IsTrue();
    }

    [Test]
    [Arguments(Way.Password, Unusable.Used, SignUpMode.Open)]
    [Arguments(Way.Passkey, Unusable.Used, SignUpMode.InviteOnly)]
    [Arguments(Way.Google, Unusable.Used, SignUpMode.Open)]
    [Arguments(Way.Password, Unusable.Revoked, SignUpMode.InviteOnly)]
    [Arguments(Way.Passkey, Unusable.Expired, SignUpMode.Open)]
    [Arguments(Way.Google, Unusable.Unknown, SignUpMode.InviteOnly)]
    public async Task A_token_that_cannot_be_used_refuses_the_account_whatever_the_mode_and_keeps_nothing(
        Way way,
        Unusable why,
        SignUpMode mode
    )
    {
        var owner = await RegisteredAccount.RegisterAsync(App, "Ana");
        var invitation = await owner.InviteAsync(App);
        var token = await MakeUnusableAsync(why, owner, invitation);
        if (why == Unusable.Expired)
            App.Clock.Advance(InvitationRules.Lifetime + TimeSpan.FromMinutes(1));
        await App.SetSignUpModeAsync(mode);
        var email = CreateEmail();

        var created = await CreateAsync(way, email, token);

        await Assert.That(created.Result.HasError<InvitationNotUsable>()).IsTrue();
        await Assert.That(await IsEmailInUseAsync(email)).IsFalse();
    }

    [Test]
    public async Task Starting_a_registration_makes_the_same_check_and_leaves_the_invitation_unused()
    {
        var owner = await RegisteredAccount.RegisterAsync(App, "Ana");
        var invitation = await owner.InviteAsync(App);
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly);

        var without = await App.Send<Result<Account>>(new StartRegistration(CreateEmail(), "Sam"));
        var wrong = await App.Send<Result<Account>>(
            new StartRegistration(CreateEmail(), "Sam", "not-a-token")
        );
        var invited = await App.Send<Result<Account>>(
            new StartRegistration(CreateEmail(), "Sam", invitation.Token)
        );

        var open = (
            await App.Send<Result<IReadOnlyList<Invitation>>>(new ListInvitations(owner.Caller))
        ).Value;
        await Assert.That(without.HasError<SignUpsClosed>()).IsTrue();
        await Assert.That(wrong.HasError<InvitationNotUsable>()).IsTrue();
        await Assert.That(invited.IsSuccess).IsTrue();
        await Assert.That(open.Select(i => i.Id)).IsEquivalentTo([invitation.Invitation.Id]);
    }

    [Test]
    [Repeat(3)]
    public async Task One_invitation_creates_one_account_when_two_people_use_it_at_the_same_moment()
    {
        var owner = await RegisteredAccount.RegisterAsync(App, "Ana");
        var invitation = await owner.InviteAsync(App);

        var both = await Task.WhenAll(
            CreateAsync(Way.Password, CreateEmail(), invitation.Token),
            CreateAsync(Way.Password, CreateEmail(), invitation.Token)
        );

        var members = (await App.Send<Result<Household>>(new GetHousehold(owner.Caller)))
            .Value
            .Members;
        await Assert.That(both.Count(c => c.Result.IsSuccess)).IsEqualTo(1);
        await Assert.That(both.Count(c => c.Result.HasError<InvitationNotUsable>())).IsEqualTo(1);
        await Assert.That(members.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments(Way.Password)]
    [Arguments(Way.Passkey)]
    public async Task An_email_already_in_use_is_refused_and_leaves_the_invitation_unused(Way way)
    {
        var owner = await RegisteredAccount.RegisterAsync(App, "Ana");
        var invitation = await owner.InviteAsync(App);
        var email = CreateEmail();
        await App.RegisterAccountAsync(email);

        var created = await CreateAsync(way, email, invitation.Token);

        var open = (
            await App.Send<Result<IReadOnlyList<Invitation>>>(new ListInvitations(owner.Caller))
        ).Value;
        await Assert.That(created.Result.HasError<EmailTaken>()).IsTrue();
        await Assert.That(open.Select(i => i.Id)).IsEquivalentTo([invitation.Invitation.Id]);
    }

    [Test]
    public async Task An_account_that_already_has_a_google_login_signs_in_whatever_the_mode_and_the_token()
    {
        var email = CreateEmail();
        var subject = CreateSubject();
        var first = await SignInAsync(subject, email, null);
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly);

        var again = await SignInAsync(subject, email, "not-a-token");

        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(again.Value.Id).IsEqualTo(first.Value.Id);
    }

    [Test]
    public async Task An_account_made_with_an_invitation_that_accepts_it_again_gets_the_household_and_nobody_else_can()
    {
        var owner = await RegisteredAccount.RegisterAsync(App, "Ana");
        var invitation = await owner.InviteAsync(App);
        var created = await CreateAsync(Way.Password, CreateEmail(), invitation.Token);
        var stranger = await RegisteredAccount.RegisterAsync(App, "Ben");

        var again = await App.Send<Result<Household>>(
            new AcceptInvitation(created.Id, invitation.Token)
        );
        var other = await App.Send<Result<Household>>(
            new AcceptInvitation(stranger.AccountId, invitation.Token)
        );

        await Assert.That(again.Value.Id).IsEqualTo(owner.Caller.HouseholdId);
        await Assert
            .That(again.Value.Members.Single(m => m.AccountId == created.Id).Role)
            .IsEqualTo(HouseholdRole.Member);
        await Assert.That(other.HasError<InvitationNotUsable>()).IsTrue();
    }

    private async Task<string> MakeUnusableAsync(
        Unusable why,
        RegisteredAccount owner,
        IssuedInvitation invitation
    )
    {
        switch (why)
        {
            case Unusable.Used:
                var other = await RegisteredAccount.RegisterAsync(App, "Cy");
                await App.Send<Result<Household>>(
                    new AcceptInvitation(other.AccountId, invitation.Token)
                );
                break;
            case Unusable.Revoked:
                await App.Send<Result>(
                    new RevokeInvitation(owner.Caller, invitation.Invitation.Id)
                );
                break;
            case Unusable.Unknown:
                return InvitationRules
                    .Issue(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow)
                    .Token;
        }

        return invitation.Token;
    }

    private async Task<CreationAttempt> CreateAsync(Way way, string email, string? token)
    {
        var id = Guid.NewGuid();
        switch (way)
        {
            case Way.Password:
                return new(
                    id,
                    await App.Send<Result>(
                        new RegisterAccountWithPassword(id, email, "Sam", Hash, token)
                    )
                );
            case Way.Passkey:
                return new(
                    id,
                    await App.Send<Result>(
                        new RegisterAccount(
                            id,
                            email,
                            "Sam",
                            SamplePasskey.With(SamplePasskey.CreateCredentialId()),
                            token
                        )
                    )
                );
            default:
                var signedIn = await SignInAsync(CreateSubject(), email, token);
                return new(signedIn.IsSuccess ? signedIn.Value.Id : id, signedIn.ToResult());
        }
    }

    private Task<Result<Account>> SignInAsync(string subject, string email, string? token) =>
        App.Send<Result<Account>>(
            new SignInWithExternalLogin("google", subject, email, true, "Sam", token)
        );

    private Task<bool> IsEmailInUseAsync(string email) =>
        App.UsePortAsync<IAccountRepository, bool>(accounts => accounts.IsEmailInUseAsync(email));

    public enum Way
    {
        Password,
        Passkey,
        Google,
    }

    public enum Unusable
    {
        Used,
        Revoked,
        Expired,
        Unknown,
    }

    private sealed record CreationAttempt(Guid Id, Result Result);
}
