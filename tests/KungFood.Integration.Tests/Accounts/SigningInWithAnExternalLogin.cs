using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Accounts;

/// <summary>The handlers behind the Google callback, without a provider.</summary>
public class SigningInWithAnExternalLogin
{
    private const string Google = "google";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_first_sign_in_creates_an_account_with_its_first_household_owned_by_it()
    {
        var email = CreateEmail();
        var subject = CreateSubject();

        var signedIn = await SignIn(subject, email.ToUpperInvariant(), true, " Sam Cook ");

        var households = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(signedIn.Value.Id)
        );
        var logins = await App.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(signedIn.Value.Id)
        );
        await Assert.That(signedIn.IsSuccess).IsTrue();
        await Assert.That(signedIn.Value.Email).IsEqualTo(email);
        await Assert.That(signedIn.Value.DisplayName).IsEqualTo("Sam Cook");
        await Assert.That(households.Value.Single().Name).IsEqualTo("Sam Cook's household");
        await Assert.That(households.Value.Single().IsOwnedBy(signedIn.Value.Id)).IsTrue();
        await Assert.That(logins.Value.Single().Subject).IsEqualTo(subject);
    }

    [Test]
    public async Task A_second_sign_in_with_the_same_subject_finds_the_same_account_and_starts_no_household()
    {
        var email = CreateEmail();
        var subject = CreateSubject();
        var first = await SignIn(subject, email, true, "Sam");

        var second = await SignIn(subject, email, true, "Sam");

        var households = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(first.Value.Id)
        );
        await Assert.That(second.Value.Id).IsEqualTo(first.Value.Id);
        await Assert.That(households.Value).HasSingleItem();
    }

    [Test]
    public async Task The_login_is_keyed_on_the_subject_so_a_changed_email_still_finds_the_account()
    {
        var email = CreateEmail();
        var subject = CreateSubject();
        var first = await SignIn(subject, email, true, "Sam");

        var later = await SignIn(subject, CreateEmail("sam.new"), true, "Sam");

        await Assert.That(later.Value.Id).IsEqualTo(first.Value.Id);
        await Assert.That(later.Value.Email).IsEqualTo(email);
    }

    [Test]
    public async Task A_different_subject_with_the_same_email_is_refused_as_a_collision()
    {
        var email = CreateEmail();
        var first = await SignIn(CreateSubject(), email, true, "Sam");

        var otherSubject = CreateSubject();
        var other = await SignIn(otherSubject, email, true, "Sam");

        var logins = await App.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(first.Value.Id)
        );
        await Assert.That(other.HasError<ExternalLoginEmailTaken>()).IsTrue();
        await Assert.That(logins.Value).HasSingleItem();
        var retry = await SignIn(otherSubject, CreateEmail(), true, "Sam");
        await Assert.That(retry.IsSuccess).IsTrue();
        await Assert.That(retry.Value.Id).IsNotEqualTo(first.Value.Id);
    }

    [Test]
    public async Task A_new_visitor_whose_email_a_passkey_account_uses_is_refused_and_nothing_is_merged()
    {
        var email = CreateEmail();
        var existing = await App.RegisterAccountAsync(email);
        var subject = CreateSubject();

        var signedIn = await SignIn(subject, email.ToUpperInvariant(), true, "Sam");

        var logins = await App.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(existing)
        );
        var again = await SignIn(subject, email, true, "Sam");
        await Assert.That(signedIn.HasError<ExternalLoginEmailTaken>()).IsTrue();
        await Assert.That(logins.Value).IsEmpty();
        await Assert.That(again.HasError<ExternalLoginEmailTaken>()).IsTrue();
    }

    [Test]
    public async Task An_unverified_email_creates_no_account()
    {
        var email = CreateEmail();
        var subject = CreateSubject();

        var signedIn = await SignIn(subject, email, false, "Sam");

        var emailStillFree = await App.Send<Result<Account>>(new StartRegistration(email, "Sam"));
        var later = await SignIn(subject, email, true, "Sam");
        await Assert.That(signedIn.HasError<ExternalLoginEmailUnverified>()).IsTrue();
        await Assert.That(emailStillFree.IsSuccess).IsTrue();
        await Assert.That(later.IsSuccess).IsTrue();
    }

    [Test]
    public async Task An_unverified_email_never_matches_an_existing_account()
    {
        var email = CreateEmail();
        var existing = await App.RegisterAccountAsync(email);

        var signedIn = await SignIn(CreateSubject(), email, false, "Sam");

        var logins = await App.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(existing)
        );
        await Assert.That(signedIn.HasError<ExternalLoginEmailUnverified>()).IsTrue();
        await Assert.That(logins.Value).IsEmpty();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("not-an-email")]
    public async Task A_new_visitor_without_a_usable_email_is_refused(string? email)
    {
        var subject = CreateSubject();

        var signedIn = await SignIn(subject, email, true, "Sam");

        var good = CreateEmail();
        var later = await SignIn(subject, good, true, "Sam");
        await Assert.That(signedIn.HasError<EmailInvalid>()).IsTrue();
        await Assert.That(later.Value.Email).IsEqualTo(good);
    }

    [Test]
    public async Task A_visitor_with_no_subject_is_refused()
    {
        var signedIn = await SignIn("", CreateEmail(), true, "Sam");

        await Assert.That(signedIn.HasError<ExternalLoginIncomplete>()).IsTrue();
    }

    [Test]
    public async Task A_visitor_with_no_name_is_called_by_the_start_of_their_email()
    {
        var email = CreateEmail("sam.cook");

        var signedIn = await SignIn(CreateSubject(), email, true, null);

        await Assert.That(signedIn.Value.DisplayName).IsEqualTo(email[..email.IndexOf('@')]);
    }

    [Test]
    public async Task Linking_gives_the_account_the_login_and_signing_in_with_it_finds_that_account()
    {
        var existing = await App.RegisterAccountAsync(CreateEmail());
        var subject = CreateSubject();

        var linked = await App.Send<Result>(new LinkExternalLogin(existing, Google, subject));
        var signedIn = await SignIn(subject, CreateEmail("other"), true, "Sam");

        await Assert.That(linked.IsSuccess).IsTrue();
        await Assert.That(signedIn.Value.Id).IsEqualTo(existing);
    }

    [Test]
    public async Task A_login_already_linked_to_another_account_cannot_be_linked_again()
    {
        var first = await App.RegisterAccountAsync(CreateEmail());
        var second = await App.RegisterAccountAsync(CreateEmail("alex"));
        var subject = CreateSubject();
        await App.Send<Result>(new LinkExternalLogin(first, Google, subject));

        var stolen = await App.Send<Result>(new LinkExternalLogin(second, Google, subject));
        var signedIn = await SignIn(subject, CreateEmail(), true, "Sam");

        var logins = await App.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(second)
        );
        await Assert.That(stolen.HasError<ExternalLoginTaken>()).IsTrue();
        await Assert.That(signedIn.Value.Id).IsEqualTo(first);
        await Assert.That(logins.Value).IsEmpty();
    }

    [Test]
    public async Task Linking_a_login_the_account_already_has_succeeds_and_changes_nothing()
    {
        var existing = await App.RegisterAccountAsync(CreateEmail());
        var subject = CreateSubject();
        await App.Send<Result>(new LinkExternalLogin(existing, Google, subject));

        var again = await App.Send<Result>(new LinkExternalLogin(existing, Google, subject));

        var logins = await App.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(existing)
        );
        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(logins.Value).HasSingleItem();
    }

    [Test]
    public async Task Linking_to_an_account_that_does_not_exist_is_refused()
    {
        var linked = await App.Send<Result>(
            new LinkExternalLogin(Guid.NewGuid(), Google, CreateSubject())
        );

        await Assert.That(linked.HasError<NoSuchAccount>()).IsTrue();
    }

    [Test]
    public async Task An_account_lists_the_logins_it_has()
    {
        var subject = CreateSubject();
        var google = await SignIn(subject, CreateEmail(), true, "Sam");
        var passkey = await App.RegisterAccountAsync(CreateEmail("alex"));

        var googleLogins = await App.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(google.Value.Id)
        );
        var passkeyLogins = await App.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(passkey)
        );

        await Assert.That(googleLogins.Value.Single().Subject).IsEqualTo(subject);
        await Assert.That(passkeyLogins.Value).IsEmpty();
    }

    private Task<Result<Account>> SignIn(
        string subject,
        string? email,
        bool verified,
        string? name
    ) =>
        App.Send<Result<Account>>(
            new SignInWithExternalLogin(Google, subject, email, verified, name)
        );
}
