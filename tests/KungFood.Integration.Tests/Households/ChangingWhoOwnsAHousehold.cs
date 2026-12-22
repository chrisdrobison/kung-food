using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Households;

/// <summary>Making and removing household owners.</summary>
public class ChangingWhoOwnsAHousehold
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<IReadOnlyDictionary<Guid, HouseholdRole>> GetMemberRolesAsync(
        RegisteredAccount reader
    ) =>
        (
            await App.Send<Result<Household>>(new GetHousehold(reader.Caller))
        ).Value.Members.ToDictionary(m => m.AccountId, m => m.Role);

    private async Task<(
        RegisteredAccount Ana,
        RegisteredAccount Ben,
        Caller BenCaller
    )> RegisterOwnerAndMemberAsync()
    {
        var ana = await RegisteredAccount.RegisterAsync(App, "Ana");
        var ben = await RegisteredAccount.RegisterAsync(App, "Ben");
        return (ana, ben, await ben.JoinAsync(App, ana));
    }

    [Test]
    public async Task An_owner_makes_a_member_an_owner_and_both_own_it()
    {
        var (ana, ben, _) = await RegisterOwnerAndMemberAsync();

        var made = await App.Send<Result<Household>>(new MakeOwner(ana.Caller, ben.AccountId));

        var roles = await GetMemberRolesAsync(ana);
        await Assert.That(made.IsSuccess).IsTrue();
        await Assert.That(roles[ana.AccountId]).IsEqualTo(HouseholdRole.Owner);
        await Assert.That(roles[ben.AccountId]).IsEqualTo(HouseholdRole.Owner);
    }

    [Test]
    public async Task Making_an_owner_an_owner_again_succeeds_and_changes_nothing()
    {
        var (ana, ben, _) = await RegisterOwnerAndMemberAsync();
        await App.Send<Result<Household>>(new MakeOwner(ana.Caller, ben.AccountId));

        var again = await App.Send<Result<Household>>(new MakeOwner(ana.Caller, ben.AccountId));

        await Assert.That(again.IsSuccess).IsTrue();
        await Assert
            .That((await GetMemberRolesAsync(ana)).Values)
            .IsEquivalentTo(new[] { HouseholdRole.Owner, HouseholdRole.Owner });
    }

    [Test]
    public async Task An_owner_steps_down_and_the_other_owner_is_the_only_owner()
    {
        var (ana, ben, _) = await RegisterOwnerAndMemberAsync();
        await App.Send<Result<Household>>(new MakeOwner(ana.Caller, ben.AccountId));

        var stepped = await App.Send<Result<Household>>(new StepDownAsOwner(ana.Caller));

        var roles = await GetMemberRolesAsync(ana);
        await Assert.That(stepped.IsSuccess).IsTrue();
        await Assert.That(roles[ana.AccountId]).IsEqualTo(HouseholdRole.Member);
        await Assert.That(roles[ben.AccountId]).IsEqualTo(HouseholdRole.Owner);
    }

    [Test]
    public async Task The_only_owner_cannot_step_down()
    {
        var (ana, _, _) = await RegisterOwnerAndMemberAsync();

        var refused = await App.Send<Result<Household>>(new StepDownAsOwner(ana.Caller));

        await Assert.That(refused.HasError<LastOwner>()).IsTrue();
        await Assert
            .That((await GetMemberRolesAsync(ana))[ana.AccountId])
            .IsEqualTo(HouseholdRole.Owner);
    }

    [Test]
    public async Task A_member_cannot_change_anyones_role()
    {
        var (ana, ben, benCaller) = await RegisterOwnerAndMemberAsync();

        var made = await App.Send<Result<Household>>(new MakeOwner(benCaller, ben.AccountId));
        var stepped = await App.Send<Result<Household>>(new StepDownAsOwner(benCaller));

        await Assert.That(made.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(stepped.HasError<NotAnOwner>()).IsTrue();
        await Assert
            .That((await GetMemberRolesAsync(ana))[ben.AccountId])
            .IsEqualTo(HouseholdRole.Member);
    }

    [Test]
    public async Task A_member_made_an_owner_can_invite()
    {
        var (ana, ben, benCaller) = await RegisterOwnerAndMemberAsync();
        var before = await App.Send<Result<IssuedInvitation>>(new CreateInvitation(benCaller));
        await App.Send<Result<Household>>(new MakeOwner(ana.Caller, ben.AccountId));

        var after = await App.Send<Result<IssuedInvitation>>(new CreateInvitation(benCaller));

        await Assert.That(before.HasError<NotAnOwner>()).IsTrue();
        await Assert.That(after.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Two_owners_stepping_down_at_once_leave_exactly_one_owner()
    {
        var (ana, ben, _) = await RegisterOwnerAndMemberAsync();
        await App.Send<Result<Household>>(new MakeOwner(ana.Caller, ben.AccountId));
        var benAsOwner = (
            await App.Send<Result<Caller>>(new ResolveCaller(ben.AccountId, ana.Caller.HouseholdId))
        ).Value;

        var results = await Task.WhenAll(
            App.Send<Result<Household>>(new StepDownAsOwner(ana.Caller)),
            App.Send<Result<Household>>(new StepDownAsOwner(benAsOwner))
        );

        var roles = await GetMemberRolesAsync(ana);
        await Assert.That(results.Count(r => r.IsSuccess)).IsEqualTo(1);
        await Assert.That(results.Count(r => r.HasError<LastOwner>())).IsEqualTo(1);
        await Assert.That(roles.Values.Count(r => r == HouseholdRole.Owner)).IsEqualTo(1);
    }

    [Test]
    public async Task An_account_that_is_not_a_member_cannot_be_made_an_owner()
    {
        var (ana, _, _) = await RegisterOwnerAndMemberAsync();
        var stranger = await RegisteredAccount.RegisterAsync(App, "Cy");

        var refused = await App.Send<Result<Household>>(
            new MakeOwner(ana.Caller, stranger.AccountId)
        );

        await Assert.That(refused.HasError<NoSuchMember>()).IsTrue();
        await Assert
            .That((await GetMemberRolesAsync(ana)).ContainsKey(stranger.AccountId))
            .IsFalse();
    }
}
