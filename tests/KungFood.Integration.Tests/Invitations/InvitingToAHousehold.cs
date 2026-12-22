using FluentResults;
using KungFood.Application.Invitations;
using KungFood.Domain.Invitations;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Invitations;

/// <summary>Creating, listing and revoking invitations.</summary>
public class InvitingToAHousehold
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task An_owner_creates_an_invitation_whose_token_expires_after_the_lifetime()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var created = await App.Send<Result<IssuedInvitation>>(new CreateInvitation(sam.Caller));

        var listed = await App.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );
        await Assert.That(created.IsSuccess).IsTrue();
        await Assert.That(created.Value.Invitation.HouseholdId).IsEqualTo(sam.Caller.HouseholdId);
        await Assert.That(created.Value.Invitation.CreatedBy).IsEqualTo(sam.AccountId);
        await Assert
            .That(created.Value.Invitation.ExpiresAt)
            .IsEqualTo(App.Clock.GetUtcNow() + InvitationRules.Lifetime);
        await Assert.That(listed.Value).IsEquivalentTo([created.Value.Invitation]);
    }

    [Test]
    public async Task Every_invitation_has_a_token_of_its_own()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");

        var first = await sam.InviteAsync(App);
        var second = await sam.InviteAsync(App);

        await Assert.That(first.Token).IsNotEqualTo(second.Token);
    }

    [Test]
    public async Task A_member_who_is_not_an_owner_cannot_create_list_or_revoke_invitations()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var issued = await sam.InviteAsync(App);
        var asMember = await alex.JoinAsync(App, sam);

        var create = await App.Send<Result<IssuedInvitation>>(new CreateInvitation(asMember));
        var list = await App.Send<Result<IReadOnlyList<Invitation>>>(new ListInvitations(asMember));
        var revoke = await App.Send<Result>(new RevokeInvitation(asMember, issued.Invitation.Id));
        var stillOpen = await App.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );

        await Assert.That(create.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(list.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(revoke.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(stillOpen.Value.Select(i => i.Id)).IsEquivalentTo([issued.Invitation.Id]);
    }

    [Test]
    public async Task An_owner_lists_open_invitations_without_tokens_and_not_the_expired_or_revoked_ones()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var old = (await sam.InviteAsync(App)).Invitation;
        App.Clock.Advance(TimeSpan.FromDays(6));
        var revoked = (await sam.InviteAsync(App)).Invitation;
        var open = (await sam.InviteAsync(App)).Invitation;
        await App.Send<Result>(new RevokeInvitation(sam.Caller, revoked.Id));

        var beforeExpiry = await App.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );
        App.Clock.Advance(TimeSpan.FromDays(2));
        var afterExpiry = await App.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(sam.Caller)
        );

        await Assert.That(beforeExpiry.Value.Select(i => i.Id)).IsEquivalentTo([old.Id, open.Id]);
        await Assert.That(afterExpiry.Value.Select(i => i.Id)).IsEquivalentTo([open.Id]);
    }

    [Test]
    public async Task An_owner_revokes_an_invitation_and_cannot_revoke_it_twice_or_revoke_another_households()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        var samsInvitation = (await sam.InviteAsync(App)).Invitation;

        var byAnotherHousehold = await App.Send<Result>(
            new RevokeInvitation(alex.Caller, samsInvitation.Id)
        );
        var first = await App.Send<Result>(new RevokeInvitation(sam.Caller, samsInvitation.Id));
        var second = await App.Send<Result>(new RevokeInvitation(sam.Caller, samsInvitation.Id));
        var unknown = await App.Send<Result>(new RevokeInvitation(sam.Caller, Guid.NewGuid()));

        await Assert.That(byAnotherHousehold.HasError<NoSuchInvitation>()).IsTrue();
        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(second.HasError<NoSuchInvitation>()).IsTrue();
        await Assert.That(unknown.HasError<NoSuchInvitation>()).IsTrue();
    }

    [Test]
    public async Task Another_household_does_not_see_the_invitations()
    {
        var sam = await RegisteredAccount.RegisterAsync(App, "Sam");
        var alex = await RegisteredAccount.RegisterAsync(App, "Alex");
        await sam.InviteAsync(App);

        var alexSees = await App.Send<Result<IReadOnlyList<Invitation>>>(
            new ListInvitations(alex.Caller)
        );

        await Assert.That(alexSees.Value).IsEmpty();
    }
}
