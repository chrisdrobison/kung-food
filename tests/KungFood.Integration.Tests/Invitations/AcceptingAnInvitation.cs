using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Invitations;

/// <summary>Accepting an invitation.</summary>
public class AcceptingAnInvitation
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_signed_in_person_who_accepts_becomes_a_member_not_an_owner_and_sees_the_household()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var issued = await sam.InviteAsync(App);

        var accepted = await App.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, issued.Token)
        );

        var listed = await App.Send<Result<IReadOnlyList<Household>>>(
            new ListHouseholds(alex.AccountId)
        );
        var caller = await App.Send<Result<Caller>>(
            new ResolveCaller(alex.AccountId, sam.Caller.HouseholdId)
        );
        var eaters = await App.Send<Result<IReadOnlyList<Eater>>>(new ListEaters(caller.Value));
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
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var robin = await RegisteredAccount.RegisterAsync(App, "Quinn");
        var issued = await sam.InviteAsync(App);

        var first = await App.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, issued.Token)
        );
        var second = await App.Send<Result<Household>>(
            new AcceptInvitation(robin.AccountId, issued.Token)
        );

        var members = (await App.Send<Result<Household>>(new GetHousehold(sam.Caller)))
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
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var robin = await RegisteredAccount.RegisterAsync(App, "Quinn");
        var early = await sam.InviteAsync(App);
        var late = await sam.InviteAsync(App);

        App.Clock.Advance(InvitationRules.Lifetime - TimeSpan.FromSeconds(1));
        var justBefore = await App.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, early.Token)
        );
        App.Clock.Advance(TimeSpan.FromSeconds(1));
        var atExpiry = await App.Send<Result<Household>>(
            new AcceptInvitation(robin.AccountId, late.Token)
        );

        await Assert.That(justBefore.IsSuccess).IsTrue();
        await Assert.That(atExpiry.HasError<InvitationNotUsable>()).IsTrue();
    }

    [Test]
    public async Task Expired_used_revoked_and_unknown_tokens_all_get_the_same_refusal()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var robin = await RegisteredAccount.RegisterAsync(App, "Quinn");
        var used = await sam.InviteAsync(App);
        var revoked = await sam.InviteAsync(App);
        var expired = await sam.InviteAsync(App);
        await App.Send<Result<Household>>(new AcceptInvitation(alex.AccountId, used.Token));
        await App.Send<Result>(new RevokeInvitation(sam.Caller, revoked.Invitation.Id));
        App.Clock.Advance(InvitationRules.Lifetime + TimeSpan.FromMinutes(1));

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
                await App.Send<Result<Household>>(new AcceptInvitation(robin.AccountId, token))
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
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var issued = await sam.InviteAsync(App);

        var refused = await App.Send<Result<Household>>(
            new AcceptInvitation(Guid.Empty, issued.Token)
        );

        await Assert.That(refused.HasError<InvitationNotUsable>()).IsTrue();
    }

    [Test]
    public async Task A_person_who_already_belongs_keeps_their_role_and_the_invitation_stays_open()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var issued = await sam.InviteAsync(App);

        var ownerAccepts = await App.Send<Result<Household>>(
            new AcceptInvitation(sam.AccountId, issued.Token)
        );
        var stillOpen = await App.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );
        var alexJoins = await App.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, issued.Token)
        );
        var memberAcceptsAgain = await App.Send<Result<Household>>(
            new AcceptInvitation(alex.AccountId, issued.Token)
        );

        await Assert
            .That(ownerAccepts.Value.Members.Single(m => m.AccountId == sam.AccountId).Role)
            .IsEqualTo(HouseholdRole.Owner);
        await Assert.That(stillOpen.Value.Select(i => i.Id)).IsEquivalentTo([issued.Invitation.Id]);
        await Assert.That(alexJoins.IsSuccess).IsTrue();
        await Assert.That(memberAcceptsAgain.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_used_invitation_is_no_longer_listed()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var issued = await sam.InviteAsync(App);

        await App.Send<Result<Household>>(new AcceptInvitation(alex.AccountId, issued.Token));
        var listed = await App.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );

        await Assert.That(listed.Value).IsEmpty();
    }
}
