using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Invitations;

public class AcceptingAnInvitation
{
    [Test]
    public async Task A_signed_in_person_who_accepts_becomes_a_member_not_an_owner_and_sees_the_household()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var issued = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;

        var accepted = await system.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, issued.Token)
        );

        var listed = await system.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(alex.AccountId)
        );
        var caller = await system.Send<Result<Caller>>(
            new ResolveCaller(alex.AccountId, sam.Caller.HouseholdId)
        );
        var eaters = await system.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(caller.Value));
        await Assert.That(accepted.Value.Id).IsEqualTo(sam.Caller.HouseholdId);
        await Assert
            .That(accepted.Value.Members.Single(m => m.AccountId == alex.AccountId).Role)
            .IsEqualTo(HouseholdRole.Member);
        await Assert
            .That(listed.Value.Select(h => h.Id))
            .IsEquivalentTo([alex.Caller.HouseholdId, sam.Caller.HouseholdId]);
        await Assert.That(eaters.Value.Select(e => e.Name)).IsEquivalentTo(["Sam", "Alex"]);
    }

    [Test]
    public async Task A_token_works_once_so_the_second_person_to_use_it_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var robin = await SignedUpAccount.RegisterAsync(system, "robin@example.com", "Robin");
        var issued = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;

        var first = await system.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, issued.Token)
        );
        var second = await system.Send<Result<Household>>(
            new AcceptInvitation(robin.AccountId, issued.Token)
        );

        var members = (await system.Send<Result<Household>>(new GetHousehold(sam.Caller)))
            .Value
            .Members;
        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(second.HasError<InvitationNotUsable>()).IsTrue();
        await Assert
            .That(members.Select(m => m.AccountId))
            .IsEquivalentTo([sam.AccountId, alex.AccountId]);
    }

    [Test]
    public async Task A_token_works_until_it_expires_and_not_at_the_moment_it_does()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var robin = await SignedUpAccount.RegisterAsync(system, "robin@example.com", "Robin");
        var early = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;
        var late = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;

        system.Fake<FakeClock>().Advance(InvitationRules.Lifetime - TimeSpan.FromSeconds(1));
        var justBefore = await system.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, early.Token)
        );
        system.Fake<FakeClock>().Advance(TimeSpan.FromSeconds(1));
        var atExpiry = await system.Send<Result<Household>>(
            new AcceptInvitation(robin.AccountId, late.Token)
        );

        await Assert.That(justBefore.IsSuccess).IsTrue();
        await Assert.That(atExpiry.HasError<InvitationNotUsable>()).IsTrue();
    }

    [Test]
    public async Task Expired_used_revoked_and_unknown_tokens_all_get_the_same_refusal()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var robin = await SignedUpAccount.RegisterAsync(system, "robin@example.com", "Robin");
        var used = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;
        var revoked = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;
        var expired = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;
        await system.Send<Result<Household>>(new AcceptInvitation(alex.AccountId, used.Token));
        await system.Send<Result>(new RevokeInvitation(sam.Caller, revoked.Invitation.Id));
        system.Fake<FakeClock>().Advance(InvitationRules.Lifetime + TimeSpan.FromMinutes(1));

        var refusals = new List<Result<Household>>();
        foreach (
            var token in new[]
            {
                used.Token,
                revoked.Token,
                expired.Token,
                new string('a', 43),
                "short",
                "",
                null,
            }
        )
            refusals.Add(
                await system.Send<Result<Household>>(new AcceptInvitation(robin.AccountId, token))
            );

        await Assert.That(refusals.All(r => r.IsFailed)).IsTrue();
        await Assert
            .That(refusals.Select(r => r.Errors.Single().GetType()).Distinct())
            .IsEquivalentTo([typeof(InvitationNotUsable)]);
        await Assert
            .That(refusals.Select(r => r.Errors.Single().Message).Distinct().Count())
            .IsEqualTo(1);
    }

    [Test]
    public async Task Accepting_without_an_account_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var issued = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;

        var refused = await system.Send<Result<Household>>(
            new AcceptInvitation(Guid.Empty, issued.Token)
        );

        await Assert.That(refused.HasError<InvitationNotUsable>()).IsTrue();
    }

    [Test]
    public async Task A_person_who_already_belongs_keeps_their_role_and_the_invitation_stays_open()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var issued = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;

        var ownerAccepts = await system.Send<Result<Household>>(
            new AcceptInvitation(sam.AccountId, issued.Token)
        );
        var stillOpen = await system.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );
        var alexJoins = await system.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, issued.Token)
        );
        var memberAcceptsAgain = await system.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, issued.Token)
        );

        await Assert
            .That(ownerAccepts.Value.Members.Single(m => m.AccountId == sam.AccountId).Role)
            .IsEqualTo(HouseholdRole.Owner);
        await Assert.That(stillOpen.Value.Select(i => i.Id)).IsEquivalentTo([issued.Invitation.Id]);
        await Assert.That(alexJoins.IsSuccess).IsTrue();
        await Assert.That(memberAcceptsAgain.HasError<InvitationNotUsable>()).IsTrue();
    }

    [Test]
    public async Task A_used_invitation_is_no_longer_listed()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var issued = (
            await system.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller))
        ).Value;

        await system.Send<Result<Household>>(new AcceptInvitation(alex.AccountId, issued.Token));
        var listed = await system.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );

        await Assert.That(listed.Value).IsEmpty();
    }
}
