using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Domain.Accounts;
using KungFood.Domain.Households;
using KungFood.Specs.Households;
using KungFood.Testing;

namespace KungFood.Specs.Accounts;

public class SigningInWithGoogle
{
    private const string Google = "google";

    [Test]
    public async Task A_first_sign_in_creates_an_account_with_its_first_household_owned_by_it()
    {
        await using var system = await StartAsync();

        var signedIn = await SignIn(system, "sub-1", "Sam@Example.com", true, " Sam Cook ");

        var households = await system.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(signedIn.Value.Id)
        );
        await Assert.That(signedIn.IsSuccess).IsTrue();
        await Assert.That(signedIn.Value.Email).IsEqualTo("sam@example.com");
        await Assert.That(signedIn.Value.DisplayName).IsEqualTo("Sam Cook");
        await Assert.That(households.Value.Single().Name).IsEqualTo("Sam Cook's household");
        await Assert.That(households.Value.Single().IsOwnedBy(signedIn.Value.Id)).IsTrue();
        await Assert
            .That(system.Fake<InMemoryAccountRepository>().AllExternalLogins.Single().Login.Subject)
            .IsEqualTo("sub-1");
    }

    [Test]
    public async Task A_second_sign_in_with_the_same_subject_finds_the_same_account_and_starts_no_household()
    {
        await using var system = await StartAsync();
        var first = await SignIn(system, "sub-1", "sam@example.com", true, "Sam");

        var second = await SignIn(system, "sub-1", "sam@example.com", true, "Sam");

        var households = await system.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(first.Value.Id)
        );
        await Assert.That(second.Value.Id).IsEqualTo(first.Value.Id);
        await Assert.That(system.Fake<InMemoryAccountRepository>().All).HasSingleItem();
        await Assert.That(households.Value).HasSingleItem();
    }

    [Test]
    public async Task The_login_is_keyed_on_the_subject_so_a_changed_email_still_finds_the_account()
    {
        await using var system = await StartAsync();
        var first = await SignIn(system, "sub-1", "sam@example.com", true, "Sam");

        var later = await SignIn(system, "sub-1", "sam.new@example.com", true, "Sam");

        await Assert.That(later.Value.Id).IsEqualTo(first.Value.Id);
        await Assert.That(later.Value.Email).IsEqualTo("sam@example.com");
    }

    [Test]
    public async Task A_different_subject_with_the_same_email_is_refused_as_a_collision()
    {
        await using var system = await StartAsync();
        await SignIn(system, "sub-1", "sam@example.com", true, "Sam");

        var other = await SignIn(system, "sub-2", "sam@example.com", true, "Sam");

        await Assert.That(other.HasError<ExternalEmailInUse>()).IsTrue();
        await Assert
            .That(system.Fake<InMemoryAccountRepository>().AllExternalLogins)
            .HasSingleItem();
    }

    [Test]
    public async Task A_new_visitor_whose_email_a_passkey_account_uses_is_refused_and_nothing_is_merged()
    {
        await using var system = await StartAsync();
        var existing = Guid.NewGuid();
        await system.Send<Result>(Register(existing, "sam@example.com"));

        var signedIn = await SignIn(system, "sub-1", "SAM@example.com", true, "Sam");

        await Assert.That(signedIn.HasError<ExternalEmailInUse>()).IsTrue();
        await Assert
            .That(system.Fake<InMemoryAccountRepository>().All.Select(a => a.Id))
            .IsEquivalentTo([existing]);
        await Assert.That(system.Fake<InMemoryAccountRepository>().AllExternalLogins).IsEmpty();
    }

    [Test]
    public async Task An_unverified_email_creates_no_account()
    {
        await using var system = await StartAsync();

        var signedIn = await SignIn(system, "sub-1", "sam@example.com", false, "Sam");

        await Assert.That(signedIn.HasError<ExternalEmailUnverified>()).IsTrue();
        await Assert.That(system.Fake<InMemoryAccountRepository>().All).IsEmpty();
        await Assert.That(system.Fake<InMemoryAccountRepository>().AllExternalLogins).IsEmpty();
    }

    [Test]
    public async Task An_unverified_email_never_matches_an_existing_account()
    {
        await using var system = await StartAsync();
        await system.Send<Result>(Register(Guid.NewGuid(), "sam@example.com"));

        var signedIn = await SignIn(system, "sub-1", "sam@example.com", false, "Sam");

        await Assert.That(signedIn.HasError<ExternalEmailUnverified>()).IsTrue();
        await Assert.That(system.Fake<InMemoryAccountRepository>().AllExternalLogins).IsEmpty();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("not-an-email")]
    public async Task A_new_visitor_without_a_usable_email_is_refused(string? email)
    {
        await using var system = await StartAsync();

        var signedIn = await SignIn(system, "sub-1", email, true, "Sam");

        await Assert.That(signedIn.HasError<EmailInvalid>()).IsTrue();
        await Assert.That(system.Fake<InMemoryAccountRepository>().All).IsEmpty();
    }

    [Test]
    public async Task A_visitor_with_no_subject_is_refused()
    {
        await using var system = await StartAsync();

        var signedIn = await SignIn(system, "", "sam@example.com", true, "Sam");

        await Assert.That(signedIn.HasError<ExternalLoginIncomplete>()).IsTrue();
    }

    [Test]
    public async Task A_visitor_with_no_name_is_called_by_the_start_of_their_email()
    {
        await using var system = await StartAsync();

        var signedIn = await SignIn(system, "sub-1", "sam.cook@example.com", true, null);

        await Assert.That(signedIn.Value.DisplayName).IsEqualTo("sam.cook");
    }

    [Test]
    public async Task Linking_gives_the_account_the_login_and_signing_in_with_it_finds_that_account()
    {
        await using var system = await StartAsync();
        var existing = Guid.NewGuid();
        await system.Send<Result>(Register(existing, "sam@example.com"));

        var linked = await system.Send<Result>(new LinkExternalLogin(existing, Google, "sub-9"));
        var signedIn = await SignIn(system, "sub-9", "other@example.com", true, "Sam");

        await Assert.That(linked.IsSuccess).IsTrue();
        await Assert.That(signedIn.Value.Id).IsEqualTo(existing);
        await Assert.That(system.Fake<InMemoryAccountRepository>().All).HasSingleItem();
    }

    [Test]
    public async Task A_login_already_linked_to_another_account_cannot_be_linked_again()
    {
        await using var system = await StartAsync();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await system.Send<Result>(Register(first, "sam@example.com"));
        await system.Send<Result>(
            new RegisterAccount(second, "alex@example.com", "Alex", SamplePasskey.With([4, 5, 6]))
        );
        await system.Send<Result>(new LinkExternalLogin(first, Google, "sub-9"));

        var stolen = await system.Send<Result>(new LinkExternalLogin(second, Google, "sub-9"));
        var signedIn = await SignIn(system, "sub-9", "sam@example.com", true, "Sam");

        await Assert.That(stolen.HasError<ExternalLoginTaken>()).IsTrue();
        await Assert.That(signedIn.Value.Id).IsEqualTo(first);
        await Assert
            .That(system.Fake<InMemoryAccountRepository>().AllExternalLogins)
            .HasSingleItem();
    }

    [Test]
    public async Task Linking_a_login_the_account_already_has_succeeds_and_changes_nothing()
    {
        await using var system = await StartAsync();
        var existing = Guid.NewGuid();
        await system.Send<Result>(Register(existing, "sam@example.com"));
        await system.Send<Result>(new LinkExternalLogin(existing, Google, "sub-9"));

        var again = await system.Send<Result>(new LinkExternalLogin(existing, Google, "sub-9"));

        await Assert.That(again.IsSuccess).IsTrue();
        await Assert
            .That(system.Fake<InMemoryAccountRepository>().AllExternalLogins)
            .HasSingleItem();
    }

    [Test]
    public async Task Linking_to_an_account_that_does_not_exist_is_refused()
    {
        await using var system = await StartAsync();

        var linked = await system.Send<Result>(
            new LinkExternalLogin(Guid.NewGuid(), Google, "sub-9")
        );

        await Assert.That(linked.HasError<NoSuchAccount>()).IsTrue();
    }

    [Test]
    public async Task An_account_lists_the_logins_it_has()
    {
        await using var system = await StartAsync();
        var google = await SignIn(system, "sub-1", "sam@example.com", true, "Sam");
        var passkey = Guid.NewGuid();
        await system.Send<Result>(Register(passkey, "alex@example.com"));

        var googleLogins = await system.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(google.Value.Id)
        );
        var passkeyLogins = await system.Send<Result<IReadOnlyList<ExternalLogin>>>(
            new ListExternalLogins(passkey)
        );

        await Assert.That(googleLogins.Value.Single().Subject).IsEqualTo("sub-1");
        await Assert.That(passkeyLogins.Value).IsEmpty();
    }

    private static Task<Result<Account>> SignIn(
        SpecSystem system,
        string subject,
        string? email,
        bool verified,
        string? name
    ) =>
        system.Send<Result<Account>>(
            new SignInWithExternalLogin(Google, subject, email, verified, name)
        );

    private static RegisterAccount Register(Guid id, string email) =>
        new(id, email, "Sam", SamplePasskey.With([1, 2, 3]));

    private static Task<SpecSystem> StartAsync() => AccountsAndHouseholds.StartAsync();
}
