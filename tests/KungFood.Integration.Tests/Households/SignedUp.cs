using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Households;

// An account that registered through the bus, with the caller for the household registering gave it.
internal sealed record SignedUp(Guid AccountId, Caller Caller)
{
    public static async Task<SignedUp> RegisterAsync(UseCaseSystem app, string displayName)
    {
        var id = Guid.NewGuid();
        await app.Send<Result>(AccountScenes.Register(id, AccountScenes.NewEmail(), displayName));
        var household = (
            await app.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(id))
        ).Value.Single();
        var caller = await app.Send<Result<Caller>>(new ResolveCaller(id, household.Id));
        return new SignedUp(id, caller.Value);
    }

    public async Task<IssuedInvitation> InviteAsync(UseCaseSystem app) =>
        (await app.Send<Result<IssuedInvitation>>(new CreateInvitation(Caller))).Value;

    /// <summary>Joins the owner's household as a member and returns the caller for it.</summary>
    public async Task<Caller> JoinAsync(UseCaseSystem app, SignedUp owner)
    {
        var issued = await owner.InviteAsync(app);
        await app.Send<Result<Household>>(new AcceptInvitation(AccountId, issued.Token));
        return (
            await app.Send<Result<Caller>>(new ResolveCaller(AccountId, owner.Caller.HouseholdId))
        ).Value;
    }
}
