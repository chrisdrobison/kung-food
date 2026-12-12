using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using KungFood.Testing;

namespace KungFood.Specs.Invitations;

public class InvitingToAHousehold
{
    [Test]
    public async Task An_owner_creates_an_invitation_whose_token_expires_after_the_lifetime()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var created = await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller));

        var now = system.Fake<FakeClock>().GetUtcNow();
        await Assert.That(created.IsSuccess).IsTrue();
        await Assert.That(created.Value.Invitation.HouseholdId).IsEqualTo(sam.Caller.HouseholdId);
        await Assert.That(created.Value.Invitation.CreatedBy).IsEqualTo(sam.AccountId);
        await Assert
            .That(created.Value.Invitation.ExpiresAt)
            .IsEqualTo(now + InvitationRules.Lifetime);
        await Assert.That(InvitationRules.Lifetime).IsEqualTo(TimeSpan.FromDays(7));
    }

    [Test]
    public async Task A_token_is_url_safe_carries_at_least_128_bits_and_differs_every_time()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var first = (await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller)))
            .Value
            .Token;
        var second = (await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller)))
            .Value
            .Token;

        await Assert.That(first).IsNotEqualTo(second);
        await Assert.That(first.Length * 6).IsGreaterThanOrEqualTo(128);
        await Assert.That(first.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')).IsTrue();
    }

    [Test]
    public async Task Only_the_hash_of_the_token_is_kept()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var created = await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller));

        var stored = system.Fake<InMemoryInvitationRepository>().StoredHashes.Single();
        await Assert.That(stored).IsEquivalentTo(InvitationRules.HashOf(created.Value.Token)!);
        await Assert.That(stored.Length).IsEqualTo(32);
    }

    [Test]
    public async Task A_member_who_is_not_an_owner_cannot_create_list_or_revoke_invitations()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var issued = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;
        await system.Send<Result<Household>>(new AcceptInvitation(alex.AccountId, issued.Token));
        var asMember = await system.Send<Result<Caller>>(
            new ResolveCaller(alex.AccountId, sam.Caller.HouseholdId)
        );

        var create = await system.Send<Result<IssuedInvitation>>(
            new CreateInvitation(asMember.Value)
        );
        var list = await system.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(asMember.Value)
        );
        var revoke = await system.Send<Result>(
            new RevokeInvitation(asMember.Value, issued.Invitation.Id)
        );

        await Assert.That(create.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(list.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(revoke.HasError<NotAnOwner>()).IsTrue();
    }

    [Test]
    public async Task An_owner_lists_open_invitations_without_tokens_and_not_the_expired_or_revoked_ones()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var old = (await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller)))
            .Value
            .Invitation;
        system.Fake<FakeClock>().Advance(TimeSpan.FromDays(6));
        var revoked = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        )
            .Value
            .Invitation;
        var open = (await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller)))
            .Value
            .Invitation;
        await system.Send<Result>(new RevokeInvitation(sam.Caller, revoked.Id));

        var beforeExpiry = await system.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );
        system.Fake<FakeClock>().Advance(TimeSpan.FromDays(2));
        var afterExpiry = await system.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );

        await Assert.That(beforeExpiry.Value.Select(i => i.Id)).IsEquivalentTo([old.Id, open.Id]);
        await Assert.That(afterExpiry.Value.Select(i => i.Id)).IsEquivalentTo([open.Id]);
    }

    [Test]
    public async Task An_owner_revokes_an_invitation_and_cannot_revoke_it_twice_or_revoke_another_households()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var samsInvitation = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        )
            .Value
            .Invitation;

        var byAnotherHousehold = await system.Send<Result>(
            new RevokeInvitation(alex.Caller, samsInvitation.Id)
        );
        var first = await system.Send<Result>(new RevokeInvitation(sam.Caller, samsInvitation.Id));
        var second = await system.Send<Result>(new RevokeInvitation(sam.Caller, samsInvitation.Id));
        var unknown = await system.Send<Result>(new RevokeInvitation(sam.Caller, Guid.NewGuid()));

        await Assert.That(byAnotherHousehold.HasError<NoSuchInvitation>()).IsTrue();
        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(second.HasError<NoSuchInvitation>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchInvitation>()).IsTrue();
    }

    [Test]
    public async Task Another_household_does_not_see_the_invitations()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller));

        var alexSees = await system.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(alex.Caller)
        );

        await Assert.That(alexSees.Value).IsEmpty();
    }
}
