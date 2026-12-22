using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Accounts;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Admin;

/// <summary>Sign-up invites: each makes an account with its own household, whatever the mode.</summary>
[NotInParallel]
public class SignUpInvites
{
    private const string Page = "https://kitchen.test/register";
    private const string Hash = "a-password-hash";
    private static readonly DateTimeOffset Noon = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [After(Test)]
    public Task ReopenSignUpsAsync() => App.SetSignUpModeAsync(SignUpMode.Open);

    [Test]
    [Arguments(Way.Password)]
    [Arguments(Way.Passkey)]
    [Arguments(Way.Google)]
    public async Task An_invite_creates_an_account_and_a_household_it_owns_on_an_invite_only_server_and_cannot_be_used_again(
        Way way
    )
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var invite = await MakeAsync(admin, null);
        await App.SetSignUpModeAsync(SignUpMode.InviteOnly);
        var email = CreateEmail("cy");

        var created = await CreateAsync(way, email, invite.Token);
        var again = await CreateAsync(way, CreateEmail("dee"), invite.Token);

        var households = (
            await App.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(created.Id))
        ).Value;
        await Assert.That(created.Result.IsSuccess).IsTrue();
        await Assert.That(households.Count).IsEqualTo(1);
        await Assert
            .That(households.Single().Members.Single(m => m.AccountId == created.Id).Role)
            .IsEqualTo(HouseholdRole.Owner);
        await Assert.That(again.Result.HasError<InvitationNotUsable>()).IsTrue();
        await Assert.That(await ListOpenInvitesAsync()).DoesNotContain(i => i.Id == invite.Id);
    }

    [Test]
    public async Task An_invite_bound_to_an_email_refuses_another_address_keeps_nothing_and_still_works_for_its_own()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var cy = CreateEmail("cy");
        var dee = CreateEmail("dee");
        var invite = await MakeAsync(admin, cy);

        var wrong = await CreateAsync(Way.Password, dee, invite.Token);
        var started = await App.Send<Result<Account>>(
            new StartRegistration(dee, "Dee", invite.Token)
        );
        var wrongByGoogle = await CreateAsync(Way.Google, dee, invite.Token);
        var right = await CreateAsync(Way.Password, $" {cy.ToUpperInvariant()} ", invite.Token);

        await Assert.That(wrong.Result.HasError<InvitationForAnotherEmail>()).IsTrue();
        await Assert.That(started.HasError<InvitationForAnotherEmail>()).IsTrue();
        await Assert.That(wrongByGoogle.Result.HasError<InvitationForAnotherEmail>()).IsTrue();
        await Assert.That(await IsEmailInUseAsync(dee)).IsFalse();
        await Assert.That(right.Result.IsSuccess).IsTrue();
        await Assert.That(await IsEmailInUseAsync(cy)).IsTrue();
    }

    [Test]
    public async Task A_token_that_is_unknown_revoked_or_expired_refuses_the_account_and_keeps_nothing()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var revoked = await MakeAsync(admin, null);
        await App.Send<Result>(new RevokeSignUpInvite(admin, revoked.Id));
        var unknown = SignUpInviteRules.Issue(Guid.NewGuid(), null, admin, Noon).Token;
        var expiring = await MakeAsync(admin, null);
        App.Clock.Advance(SignUpInviteRules.Lifetime + TimeSpan.FromMinutes(1));

        foreach (var token in new[] { revoked.Token, unknown, expiring.Token })
        {
            var email = CreateEmail();
            var created = await CreateAsync(Way.Password, email, token);
            await Assert.That(created.Result.HasError<InvitationNotUsable>()).IsTrue();
            await Assert.That(await IsEmailInUseAsync(email)).IsFalse();
        }
    }

    [Test]
    public async Task An_invite_works_the_moment_before_14_days_are_up_and_not_at_the_moment()
    {
        App.Clock.Set(Noon);
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var early = await MakeAsync(admin, null);
        var late = await MakeAsync(admin, null);

        App.Clock.Set(Noon + SignUpInviteRules.Lifetime - TimeSpan.FromSeconds(1));
        var before = await CreateAsync(Way.Password, CreateEmail(), early.Token);
        App.Clock.Set(Noon + SignUpInviteRules.Lifetime);
        var at = await CreateAsync(Way.Password, CreateEmail(), late.Token);

        await Assert.That(early.ExpiresAt).IsEqualTo(Noon + TimeSpan.FromDays(14));
        await Assert.That(before.Result.IsSuccess).IsTrue();
        await Assert.That(at.Result.HasError<InvitationNotUsable>()).IsTrue();
    }

    [Test]
    [Repeat(3)]
    public async Task Eight_registrations_racing_for_one_invite_create_exactly_one_account()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var invite = await MakeAsync(admin, null);
        var emails = Enumerable.Range(0, 8).Select(_ => CreateEmail()).ToArray();

        var all = await Task.WhenAll(
            emails.Select(email => CreateAsync(Way.Password, email, invite.Token))
        );

        var made = 0;
        foreach (var email in emails)
            made += await IsEmailInUseAsync(email) ? 1 : 0;
        await Assert.That(all.Count(c => c.Result.IsSuccess)).IsEqualTo(1);
        await Assert.That(all.Count(c => c.Result.HasError<InvitationNotUsable>())).IsEqualTo(7);
        await Assert.That(made).IsEqualTo(1);
    }

    [Test]
    public async Task An_email_already_in_use_is_refused_and_leaves_the_invite_open()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var invite = await MakeAsync(admin, null);
        var email = CreateEmail();
        await App.RegisterAccountAsync(email);

        var created = await CreateAsync(Way.Password, email, invite.Token);

        await Assert.That(created.Result.HasError<EmailTaken>()).IsTrue();
        await Assert.That(await ListOpenInvitesAsync()).Contains(i => i.Id == invite.Id);
    }

    [Test]
    public async Task An_account_that_already_has_a_google_login_signs_in_and_leaves_the_invite_open()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var email = CreateEmail("cy");
        var subject = CreateSubject();
        var first = await SignInAsync(subject, email, null);
        var invite = await MakeAsync(admin, CreateEmail("dee"));

        var again = await SignInAsync(subject, email, invite.Token);

        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(again.Value.Id).IsEqualTo(first.Value.Id);
        await Assert.That(await ListOpenInvitesAsync()).Contains(i => i.Id == invite.Id);
    }

    [Test]
    public async Task Checking_a_token_says_only_whether_it_works_and_never_uses_it()
    {
        var admin = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var bound = await MakeAsync(admin, CreateEmail("cy"));
        var revoked = await MakeAsync(admin, null);
        await App.Send<Result>(new RevokeSignUpInvite(admin, revoked.Id));

        var usable = await App.Send<Result>(new CheckSignUpInvite(bound.Token));
        var usableAgain = await App.Send<Result>(new CheckSignUpInvite(bound.Token));
        var dead = await App.Send<Result>(new CheckSignUpInvite(revoked.Token));
        var malformed = await App.Send<Result>(new CheckSignUpInvite("not-a-token"));
        var missing = await App.Send<Result>(new CheckSignUpInvite(null));

        await Assert.That(usable.IsSuccess).IsTrue();
        await Assert.That(usableAgain.IsSuccess).IsTrue();
        await Assert.That(dead.HasError<InvitationNotUsable>()).IsTrue();
        await Assert.That(malformed.HasError<InvitationNotUsable>()).IsTrue();
        await Assert.That(missing.HasError<InvitationNotUsable>()).IsTrue();
    }

    [Test]
    public async Task The_list_has_open_invites_only_oldest_first_with_the_admin_who_made_them()
    {
        App.Clock.Set(Noon);
        var token = Guid.NewGuid().ToString("N");
        var ana = await App.RegisterAccountAsync(CreateEmail("ana"), $"Ana {token}");
        var ben = await App.RegisterAccountAsync(CreateEmail("ben"), $"Ben {token}");
        var first = await MakeAsync(ana, CreateEmail("cy"));
        App.Clock.Set(Noon.AddMinutes(1));
        var second = await MakeAsync(ben, null);
        var used = await MakeAsync(ana, null);
        var revoked = await MakeAsync(ana, null);
        await CreateAsync(Way.Password, CreateEmail(), used.Token);
        await App.Send<Result>(new RevokeSignUpInvite(ana, revoked.Id));
        var expiring = await MakeAsync(ana, null);

        App.Clock.Set(Noon.AddMinutes(2));
        var open = (await ListOpenInvitesAsync()).Where(i => i.MadeBy.EndsWith(token)).ToList();

        await Assert
            .That(open.Select(i => i.Id))
            .IsEquivalentTo(
                [first.Id, second.Id, expiring.Id],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert
            .That(open.Select(i => i.MadeBy))
            .IsEquivalentTo([$"Ana {token}", $"Ben {token}", $"Ana {token}"]);
        await Assert.That(open[0].Email).IsNotNull();
        await Assert.That(open[1].Email).IsNull();
        await Assert.That(open[0].ExpiresAt).IsEqualTo(Noon + SignUpInviteRules.Lifetime);
    }

    [Test]
    public async Task Making_and_revoking_are_recorded_with_the_invite_as_the_target_and_the_revoked_one_leaves_the_list()
    {
        App.Clock.Set(Noon);
        var email = CreateEmail("ana");
        var ana = await App.RegisterAccountAsync(email, "Ana");
        var bound = CreateEmail("cy");
        var withEmail = await MakeAsync(ana, bound);
        App.Clock.Set(Noon.AddSeconds(1));
        var anyone = await MakeAsync(ana, null);
        App.Clock.Set(Noon.AddMinutes(1));
        var revoked = await App.Send<Result>(new RevokeSignUpInvite(ana, withEmail.Id));

        var entries = (await App.Send<Result<AdminActionPage>>(new ListAdminActions(ana, null, 1)))
            .Value
            .Entries;

        await Assert.That(revoked.IsSuccess).IsTrue();
        await Assert
            .That(entries.Select(e => (e.Action, e.TargetId, e.TargetName)))
            .IsEquivalentTo(
                [
                    (AdminActionKind.SignUpInviteRevoked, withEmail.Id, bound),
                    (AdminActionKind.SignUpInviteMade, anyone.Id, "Anyone"),
                    (AdminActionKind.SignUpInviteMade, withEmail.Id, bound),
                ],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(entries.All(e => e.TargetKind == AdminTargetKind.SignUpInvite)).IsTrue();
        await Assert.That(entries.All(e => e.AdminEmail == email)).IsTrue();
        await Assert.That(entries[0].At).IsEqualTo(Noon.AddMinutes(1));
        await Assert.That(await ListOpenInvitesAsync()).DoesNotContain(i => i.Id == withEmail.Id);
    }

    [Test]
    public async Task Revoking_an_unknown_used_or_revoked_invite_is_refused_and_records_nothing_and_using_one_records_nothing()
    {
        var ana = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var used = await MakeAsync(ana, null);
        var revoked = await MakeAsync(ana, null);
        await App.Send<Result>(new RevokeSignUpInvite(ana, revoked.Id));
        await CreateAsync(Way.Password, CreateEmail(), used.Token);

        var unknown = await App.Send<Result>(new RevokeSignUpInvite(ana, Guid.NewGuid()));
        var wasUsed = await App.Send<Result>(new RevokeSignUpInvite(ana, used.Id));
        var again = await App.Send<Result>(new RevokeSignUpInvite(ana, revoked.Id));

        var entries = (await App.Send<Result<AdminActionPage>>(new ListAdminActions(ana, null, 1)))
            .Value
            .Entries;
        await Assert.That(unknown.HasError<NoSuchSignUpInvite>()).IsTrue();
        await Assert.That(wasUsed.HasError<NoSuchSignUpInvite>()).IsTrue();
        await Assert.That(again.HasError<NoSuchSignUpInvite>()).IsTrue();
        await Assert.That(entries.Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_malformed_email_is_refused_and_an_email_to_send_needs_an_address()
    {
        var ana = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");

        var malformed = await App.Send<Result<CreateSignUpInviteResult>>(
            new CreateSignUpInvite(ana, "not an email", false, Page)
        );
        var nowhere = await App.Send<Result<CreateSignUpInviteResult>>(
            new CreateSignUpInvite(ana, "  ", true, Page)
        );

        await Assert.That(malformed.HasError<EmailInvalid>()).IsTrue();
        await Assert.That(nowhere.HasError<SignUpInviteNotEmailable>()).IsTrue();
        await Assert
            .That(
                (await App.Send<Result<AdminActionPage>>(new ListAdminActions(ana, null, 1)))
                    .Value
                    .Entries
            )
            .IsEmpty();
    }

    [Test]
    public async Task Emailing_the_link_sends_one_mail_to_that_address_with_the_link_and_the_date_the_invite_stops_working()
    {
        App.Clock.Set(Noon);
        var ana = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana Admin");
        var cy = CreateEmail("cy");

        var made = await MakeAsync(ana, $" {cy.ToUpperInvariant()} ", sendEmail: true);

        var mail = (await App.Inbox.WaitForMailTo(cy)).Single();
        var link = mail.FindFirstLink();
        await Assert.That(made.Emailed).IsTrue();
        await Assert.That(mail.To).IsEquivalentTo([cy]);
        await Assert.That(mail.Subject).IsEqualTo("You're invited to Kung Food");
        await Assert.That(link).IsEqualTo($"{Page}#{made.Token}");
        await Assert.That(made.Token.Length).IsEqualTo(43);
        await Assert
            .That(mail.Text)
            .IsEqualTo(
                "Ana Admin invited you to make an account on Kung Food.\n\n"
                    + "This link works once, until 2 January 2027:\n\n"
                    + $"{link}\n"
            );
    }

    [Test]
    public async Task A_mail_that_fails_keeps_the_invite_and_says_it_was_not_sent()
    {
        var ana = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var cy = CreateEmail("cy");
        App.Mail.RefuseMailTo(cy);

        var made = await MakeAsync(ana, cy, sendEmail: true);

        await Assert.That(made.Emailed).IsFalse();
        await Assert.That(await ListOpenInvitesAsync()).Contains(i => i.Id == made.Id);
        await Assert.That(await App.Inbox.ReadMailToAsync(cy)).IsEmpty();
    }

    [Test]
    public async Task An_invite_made_without_asking_for_mail_sends_none()
    {
        var ana = await App.RegisterAccountAsync(CreateEmail("ana"), "Ana");
        var cy = CreateEmail("cy");

        var made = await MakeAsync(ana, cy);
        var flush = CreateEmail("flush");
        await MakeAsync(ana, flush, sendEmail: true);
        await App.Inbox.WaitForMailTo(flush);

        await Assert.That(made.Emailed).IsFalse();
        await Assert.That(await App.Inbox.ReadMailToAsync(cy)).IsEmpty();
    }

    private async Task<CreateSignUpInviteResult> MakeAsync(
        Guid admin,
        string? email,
        bool sendEmail = false
    )
    {
        var made = await App.Send<Result<CreateSignUpInviteResult>>(
            new CreateSignUpInvite(admin, email, sendEmail, Page)
        );
        await Assert.That(made.IsSuccess).IsTrue();
        return made.Value;
    }

    private async Task<IReadOnlyList<OpenSignUpInvite>> ListOpenInvitesAsync() =>
        (await App.Send<Result<IReadOnlyList<OpenSignUpInvite>>>(new ListSignUpInvites())).Value;

    private async Task<CreationAttempt> CreateAsync(Way way, string email, string token)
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
        App.UsePortAsync<IAccountRepository, bool>(accounts =>
            accounts.IsEmailInUseAsync(AccountRules.CleanEmail(email))
        );

    public enum Way
    {
        Password,
        Passkey,
        Google,
    }

    private sealed record CreationAttempt(Guid Id, Result Result);
}
