using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Accounts;

/// <summary>Registering an account through the bus.</summary>
public class RegisteringAnAccount
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Starting_a_registration_with_a_new_email_is_accepted_and_names_the_account_to_create()
    {
        var email = CreateEmail();

        var started = await App.Send<Result<Account>>(
            new StartRegistration($" {email.ToUpperInvariant()} ", " Sam Cook ")
        );

        var stored = await App.Send<Result<Account>>(new GetAccount(started.Value.Id));
        var again = await App.Send<Result<Account>>(new StartRegistration(email, "Sam"));
        await Assert.That(started.IsSuccess).IsTrue();
        await Assert.That(started.Value.Email).IsEqualTo(email);
        await Assert.That(started.Value.DisplayName).IsEqualTo("Sam Cook");
        await Assert.That(started.Value.Id).IsNotEqualTo(Guid.Empty);
        await Assert.That(stored.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Starting_a_registration_with_an_unusable_email_is_refused()
    {
        var started = await App.Send<Result<Account>>(new StartRegistration("not-an-email", "Sam"));

        await Assert.That(started.HasError<EmailInvalid>()).IsTrue();
    }

    [Test]
    public async Task Starting_a_registration_without_a_display_name_is_refused()
    {
        var started = await App.Send<Result<Account>>(new StartRegistration(CreateEmail(), "   "));

        await Assert.That(started.HasError<DisplayNameMissing>()).IsTrue();
    }

    [Test]
    public async Task Starting_a_registration_with_a_display_name_over_one_hundred_characters_is_refused()
    {
        var started = await App.Send<Result<Account>>(
            new StartRegistration(CreateEmail(), new string('a', 101))
        );

        await Assert.That(started.HasError<DisplayNameTooLong>()).IsTrue();
    }

    [Test]
    public async Task Starting_a_registration_with_an_email_already_in_use_is_refused_whatever_its_case()
    {
        var email = CreateEmail();
        await App.RegisterAccountAsync(email);

        var started = await App.Send<Result<Account>>(
            new StartRegistration(email.ToUpperInvariant(), "Another Sam")
        );

        await Assert.That(started.HasError<EmailTaken>()).IsTrue();
    }

    [Test]
    public async Task Registering_an_account_stores_it_with_the_cleaned_up_email_and_name()
    {
        var id = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();
        var email = CreateEmail();

        var created = await App.Send<Result>(
            Register(id, $" {email.ToUpperInvariant()}", " Sam ", credential)
        );

        var stored = await App.Send<Result<Account>>(new GetAccount(id));
        var passkeys = await App.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(id));
        await Assert.That(created.IsSuccess).IsTrue();
        await Assert.That(stored.Value).IsEqualTo(new Account(id, email, "Sam"));
        await Assert
            .That(passkeys.Value.Select(p => p.CredentialId.ToArray()))
            .IsEquivalentTo([credential]);
    }

    [Test]
    public async Task Registering_a_second_account_with_the_same_email_is_refused_and_keeps_the_first()
    {
        var email = CreateEmail();
        var first = await App.RegisterAccountAsync(email);
        var second = Guid.NewGuid();

        var created = await App.Send<Result>(Register(second, email.ToUpperInvariant(), "Other"));

        var kept = await App.Send<Result<Account>>(new GetAccount(first));
        var refused = await App.Send<Result<Account>>(new GetAccount(second));
        var passkeys = await App.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(second));
        await Assert.That(created.HasError<EmailTaken>()).IsTrue();
        await Assert.That(kept.Value.DisplayName).IsEqualTo("Sam");
        await Assert.That(refused.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(passkeys.Value).IsEmpty();
    }

    [Test]
    public async Task Registering_an_account_with_a_blank_display_name_is_refused()
    {
        var id = Guid.NewGuid();
        var email = CreateEmail();

        var created = await App.Send<Result>(Register(id, email, ""));

        var stored = await App.Send<Result<Account>>(new GetAccount(id));
        var passkeys = await App.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(id));
        var emailStillFree = await App.Send<Result<Account>>(new StartRegistration(email, "Sam"));
        await Assert.That(created.HasError<DisplayNameMissing>()).IsTrue();
        await Assert.That(stored.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(passkeys.Value).IsEmpty();
        await Assert.That(emailStillFree.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Looking_up_an_account_returns_it_and_refuses_an_unknown_id()
    {
        var email = CreateEmail();
        var id = await App.RegisterAccountAsync(email);

        var found = await App.Send<Result<Account>>(new GetAccount(id));
        var missing = await App.Send<Result<Account>>(new GetAccount(Guid.NewGuid()));

        await Assert.That(found.Value).IsEqualTo(new Account(id, email, "Sam"));
        await Assert.That(missing.HasError<NoSuchAccount>()).IsTrue();
    }
}
