using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Integration.Tests.Accounts;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Households;

/// <summary>A registered account and the caller for its own household.</summary>
internal sealed record RegisteredAccount(Guid AccountId, Caller Caller)
{
    public static async Task<RegisteredAccount> RegisterAsync(UseCaseSystem app, string displayName)
    {
        var id = Guid.NewGuid();
        await app.Send<Result>(
            AccountScenes.Register(id, AccountScenes.CreateEmail(), displayName)
        );
        var household = (
            await app.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(id))
        ).Value.Single();
        var caller = await app.Send<Result<Caller>>(new ResolveCaller(id, household.Id));
        return new RegisteredAccount(id, caller.Value);
    }

    public async Task<IssuedInvitation> InviteAsync(UseCaseSystem app) =>
        (await app.Send<Result<IssuedInvitation>>(new CreateInvitation(Caller))).Value;

    /// <summary>Joins the owner's household as a member and returns the caller for it.</summary>
    public async Task<Caller> JoinAsync(UseCaseSystem app, RegisteredAccount owner)
    {
        var issued = await owner.InviteAsync(app);
        await app.Send<Result<Household>>(new AcceptInvitation(AccountId, issued.Token));
        return (
            await app.Send<Result<Caller>>(new ResolveCaller(AccountId, owner.Caller.HouseholdId))
        ).Value;
    }
}
