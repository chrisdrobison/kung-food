using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Domain.Accounts;
using KungFood.Specs.Households;

namespace KungFood.Specs.Accounts;

public class ManagingPasskeys
{
    private static readonly byte[] Credential = [1, 2, 3];

    [Test]
    public async Task Registering_stores_the_account_and_its_passkey_together()
    {
        await using var system = await StartAsync();
        var id = Guid.NewGuid();

        var registered = await system.Send<Result>(
            new RegisterAccount(id, "sam@example.com", "Sam", SamplePasskey.With(Credential))
        );
        var listed = await system.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(id));

        await Assert.That(registered.IsSuccess).IsTrue();
        await Assert
            .That(listed.Value.Select(p => p.CredentialId.ToArray()))
            .IsEquivalentTo([Credential]);
        await Assert.That(listed.Value.Single().PublicKey).IsEquivalentTo(new byte[] { 9, 9, 9 });
    }

    [Test]
    public async Task Registering_with_a_taken_email_stores_neither_the_account_nor_its_passkey()
    {
        await using var system = await StartAsync();
        await system.Send<Result>(
            new RegisterAccount(
                Guid.NewGuid(),
                "sam@example.com",
                "Sam",
                SamplePasskey.With(Credential)
            )
        );
        var other = Guid.NewGuid();

        var registered = await system.Send<Result>(
            new RegisterAccount(other, "SAM@example.com", "Other", SamplePasskey.With([8, 8]))
        );
        var found = await system.Send<Result<Account>>(new FindAccountByPasskey([8, 8]));
        var listed = await system.Send<Result<IReadOnlyList<Passkey>>>(new ListPasskeys(other));

        await Assert.That(registered.HasError<EmailTaken>()).IsTrue();
        await Assert.That(found.HasError<NoSuchAccount>()).IsTrue();
        await Assert.That(listed.Value).IsEmpty();
    }

    [Test]
    public async Task The_owner_of_a_credential_id_is_found_and_an_unknown_one_is_not()
    {
        await using var system = await StartAsync();
        var id = Guid.NewGuid();
        await system.Send<Result>(
            new RegisterAccount(id, "sam@example.com", "Sam", SamplePasskey.With(Credential))
        );

        var owner = await system.Send<Result<Account>>(new FindAccountByPasskey([1, 2, 3]));
        var stranger = await system.Send<Result<Account>>(new FindAccountByPasskey([3, 2, 1]));

        await Assert.That(owner.Value).IsEqualTo(new Account(id, "sam@example.com", "Sam"));
        await Assert.That(stranger.HasError<NoSuchAccount>()).IsTrue();
    }

    [Test]
    public async Task One_passkey_of_an_account_is_found_by_its_credential_id_only_for_that_account()
    {
        await using var system = await StartAsync();
        var id = Guid.NewGuid();
        await system.Send<Result>(
            new RegisterAccount(id, "sam@example.com", "Sam", SamplePasskey.With(Credential))
        );

        var mine = await system.Send<Result<Passkey>>(new GetPasskey(id, Credential));
        var someoneElses = await system.Send<Result<Passkey>>(
            new GetPasskey(Guid.NewGuid(), Credential)
        );

        await Assert.That(mine.IsSuccess).IsTrue();
        await Assert.That(someoneElses.HasError<NoSuchPasskey>()).IsTrue();
    }

    [Test]
    public async Task Recording_a_sign_in_updates_the_stored_sign_count()
    {
        await using var system = await StartAsync();
        var id = Guid.NewGuid();
        await system.Send<Result>(
            new RegisterAccount(
                id,
                "sam@example.com",
                "Sam",
                SamplePasskey.With(Credential, signCount: 0)
            )
        );

        var recorded = await system.Send<Result>(
            new RecordPasskeyUse(id, SamplePasskey.With(Credential, signCount: 7))
        );
        var stored = await system.Send<Result<Passkey>>(new GetPasskey(id, Credential));

        await Assert.That(recorded.IsSuccess).IsTrue();
        await Assert.That(stored.Value.SignCount).IsEqualTo(7u);
    }

    [Test]
    public async Task Recording_a_sign_in_for_a_passkey_the_account_does_not_have_is_refused()
    {
        await using var system = await StartAsync();
        var id = Guid.NewGuid();
        await system.Send<Result>(
            new RegisterAccount(id, "sam@example.com", "Sam", SamplePasskey.With(Credential))
        );

        var recorded = await system.Send<Result>(
            new RecordPasskeyUse(id, SamplePasskey.With([5, 5], signCount: 1))
        );

        await Assert.That(recorded.HasError<NoSuchPasskey>()).IsTrue();
    }

    [Test]
    public async Task Removing_a_passkey_leaves_the_account_without_it_and_refuses_a_second_removal()
    {
        await using var system = await StartAsync();
        var id = Guid.NewGuid();
        await system.Send<Result>(
            new RegisterAccount(id, "sam@example.com", "Sam", SamplePasskey.With(Credential))
        );

        var removed = await system.Send<Result>(new RemovePasskey(id, Credential));
        var removedAgain = await system.Send<Result>(new RemovePasskey(id, Credential));
        var owner = await system.Send<Result<Account>>(new FindAccountByPasskey(Credential));

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(removedAgain.HasError<NoSuchPasskey>()).IsTrue();
        await Assert.That(owner.HasError<NoSuchAccount>()).IsTrue();
    }

    private static Task<SpecSystem> StartAsync() => AccountsAndHouseholds.StartAsync();
}
