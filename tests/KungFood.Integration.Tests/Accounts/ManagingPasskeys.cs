using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Accounts.AccountScenes;

namespace KungFood.Integration.Tests.Accounts;

public class ManagingPasskeys
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task Registering_stores_the_account_and_its_passkey_together()
    {
        var id = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();

        var registered = await App.Send<Result>(Register(id, CreateEmail(), "Sam", credential));
        var listed = await App.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(id));

        await Assert.That(registered.IsSuccess).IsTrue();
        await Assert
            .That(listed.Value.Select(p => p.CredentialId.ToArray()))
            .IsEquivalentTo([credential]);
        await Assert.That(listed.Value.Single().PublicKey).IsEquivalentTo(new byte[] { 9, 9, 9 });
    }

    [Test]
    public async Task Registering_with_a_taken_email_stores_neither_the_account_nor_its_passkey()
    {
        var email = CreateEmail();
        await App.RegisterAccountAsync(email);
        var other = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();

        var registered = await App.Send<Result>(
            Register(other, email.ToUpperInvariant(), "Other", credential)
        );
        var found = await App.Send<Result<Account>>(new FindAccountByPasskey(credential));
        var listed = await App.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(other));

        await Assert.That(registered.HasError<EmailTaken>()).IsTrue();
        await Assert.That(found.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(listed.Value).IsEmpty();
    }

    [Test]
    public async Task The_owner_of_a_credential_id_is_found_and_an_unknown_one_is_not()
    {
        var id = Guid.NewGuid();
        var email = CreateEmail();
        var credential = SamplePasskey.CreateCredentialId();
        await App.Send<Result>(Register(id, email, "Sam", credential));

        var owner = await App.Send<Result<Account>>(new FindAccountByPasskey(credential));
        var stranger = await App.Send<Result<Account>>(
            new FindAccountByPasskey(SamplePasskey.CreateCredentialId())
        );

        await Assert.That(owner.Value).IsEqualTo(new Account(id, email, "Sam"));
        await Assert.That(stranger.HasError<NoSuchAccount>()).IsTrue();
    }

    [Test]
    public async Task One_passkey_of_an_account_is_found_by_its_credential_id_only_for_that_account()
    {
        var id = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();
        await App.Send<Result>(Register(id, CreateEmail(), "Sam", credential));

        var mine = await App.Send<Result<Passkey>>(new GetPasskey(id, credential));
        var someoneElses = await App.Send<Result<Passkey>>(
            new GetPasskey(Guid.NewGuid(), credential)
        );

        await Assert.That(mine.IsSuccess).IsTrue();
        await Assert.That(someoneElses.HasError<NoSuchPasskey>()).IsTrue();
    }

    [Test]
    public async Task Recording_a_sign_in_updates_the_stored_sign_count()
    {
        var id = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();
        await App.Send<Result>(Register(id, CreateEmail(), "Sam", credential));

        var recorded = await App.Send<Result>(
            new RecordPasskeyUse(id, SamplePasskey.With(credential, signCount: 7))
        );
        var stored = await App.Send<Result<Passkey>>(new GetPasskey(id, credential));

        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(stored.Value.SignCount).IsEqualTo(7u);
    }

    [Test]
    public async Task Recording_a_sign_in_for_a_passkey_the_account_does_not_have_is_refused()
    {
        var id = await App.RegisterAccountAsync(CreateEmail());

        var recorded = await App.Send<Result>(
            new RecordPasskeyUse(id, SamplePasskey.With(SamplePasskey.CreateCredentialId(), 1))
        );

        await Assert.That(recorded.HasError<NoSuchPasskey>()).IsTrue();
    }

    [Test]
    public async Task Removing_a_passkey_leaves_the_account_without_it_and_refuses_a_second_removal()
    {
        var id = Guid.NewGuid();
        var credential = SamplePasskey.CreateCredentialId();
        await App.Send<Result>(Register(id, CreateEmail(), "Sam", credential));
        await App.Send<Result>(new LinkExternalLogin(id, "google", CreateSubject()));

        var removed = await App.Send<Result>(new RemovePasskey(id, credential));
        var removedAgain = await App.Send<Result>(new RemovePasskey(id, credential));
        var owner = await App.Send<Result<Account>>(new FindAccountByPasskey(credential));

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(removedAgain.HasError<NoSuchPasskey>()).IsTrue();
        await Assert.That(owner.HasError<NoSuchAccount>()).IsTrue();
    }
}
