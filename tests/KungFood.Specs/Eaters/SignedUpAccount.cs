using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Specs.Accounts;

namespace KungFood.Specs.Eaters;

// An account that registered, with the caller for the household it owns.
internal sealed record SignedUpAccount(Guid AccountId, Caller Caller)
{
    public static async Task<SignedUpAccount> RegisterAsync(
        SpecSystem system,
        string email,
        string displayName
    )
    {
        var account = Guid.NewGuid();
        await system.Send<Result>(
            new RegisterAccount(account, email, displayName, SamplePasskey.With([1, 2, 3]))
        );
        var household = (
            await system.Send<Result<IReadOnlyList<Household>>>(new ListHouseholds(account))
        ).Value.Single();
        var caller = await system.Send<Result<Caller>>(new ResolveCaller(account, household.Id));
        return new SignedUpAccount(account, caller.Value);
    }
}
