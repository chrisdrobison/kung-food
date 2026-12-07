using FluentResults;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Households;

[WolverineHandler]
public static class HouseholdHandlers
{
    // A household the account is not in reads the same as one that does not exist.
    public static async Task<Result<Caller>> Handle(
        ResolveCaller query,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) =>
        query.AccountId != Guid.Empty
        && query.HouseholdId != Guid.Empty
        && await households.IsMemberAsync(query.HouseholdId, query.AccountId, cancellationToken)
            ? Result.Ok(new Caller(query.AccountId, query.HouseholdId))
            : Result.Fail<Caller>(new NoSuchHousehold());

    public static async Task<Result<IReadOnlyList<Household>>> Handle(
        ListHouseholds query,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) => Result.Ok(await households.ForAccountAsync(query.AccountId, cancellationToken));

    public static async Task<Result<Household>> Handle(
        GetHousehold query,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(query.Caller.HouseholdId, cancellationToken) is { } household
            ? Result.Ok(household)
            : Result.Fail<Household>(new NoSuchHousehold());
}
