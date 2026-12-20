using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Households;

[WolverineHandler]
public static class HouseholdHandlers
{
    // A household the account is not in reads the same as one that does not exist; only a member is told it is suspended.
    public static async Task<Result<Caller>> Handle(
        ResolveCaller query,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        if (
            query.AccountId == Guid.Empty
            || query.HouseholdId == Guid.Empty
            || !await households.IsMemberAsync(
                query.HouseholdId,
                query.AccountId,
                cancellationToken
            )
        )
            return Result.Fail<Caller>(new NoSuchHousehold());

        return await households.IsSuspendedAsync(query.HouseholdId, cancellationToken)
            ? Result.Fail<Caller>(new HouseholdSuspended())
            : Result.Ok(new Caller(query.AccountId, query.HouseholdId));
    }

    public static async Task<Result<IReadOnlyList<Household>>> Handle(
        ListHouseholds query,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) => Result.Ok(await households.ForAccountAsync(query.AccountId, cancellationToken));

    public static async Task<Result<IReadOnlyList<Household>>> Handle(
        StartHouseholdIfNone command,
        IHouseholdRepository households,
        IAccountRepository accounts,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var current = await households.ForAccountAsync(command.AccountId, cancellationToken);
        if (
            current.Count > 0
            || await accounts.FindAsync(command.AccountId, cancellationToken) is not { } account
        )
            return Result.Ok(current);

        await households.StartIfNoneAsync(
            account.Id,
            Household.StartedBy(account, Guid.CreateVersion7(), time.GetUtcNow()),
            cancellationToken
        );
        return Result.Ok(await households.ForAccountAsync(command.AccountId, cancellationToken));
    }

    public static async Task<Result<Household>> Handle(
        GetHousehold query,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(query.Caller.HouseholdId, cancellationToken) is { } household
            ? Result.Ok(household)
            : Result.Fail<Household>(new NoSuchHousehold());

    public static async Task<Result<Household>> Handle(
        RenameHousehold command,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        if (
            await households.FindAsync(command.Caller.HouseholdId, cancellationToken)
            is not { } household
        )
            return Result.Fail<Household>(new NoSuchHousehold());
        if (!household.IsOwnedBy(command.Caller.AccountId))
            return Result.Fail<Household>(new NotAnOwner());

        var renamed = household.Renamed(command.Name);
        if (HouseholdRules.NameProblem(renamed.Name) is { } problem)
            return Result.Fail<Household>(
                problem == HouseholdNameProblem.Missing
                    ? new HouseholdNameMissing()
                    : new HouseholdNameTooLong(HouseholdRules.NameMaxLength)
            );

        await households.RenameAsync(renamed.Id, renamed.Name, cancellationToken);
        return Result.Ok(renamed);
    }

    public static async Task<Result<Household>> Handle(
        MakeOwner command,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        if (
            await households.FindAsync(command.Caller.HouseholdId, cancellationToken)
            is not { } household
        )
            return Result.Fail<Household>(new NoSuchHousehold());
        if (!household.IsOwnedBy(command.Caller.AccountId))
            return Result.Fail<Household>(new NotAnOwner());
        if (!household.HasMember(command.AccountId))
            return Result.Fail<Household>(new NoSuchMember());

        await households.MakeOwnerAsync(household.Id, command.AccountId, cancellationToken);
        return Result.Ok(household.MadeOwner(command.AccountId));
    }

    public static async Task<Result<Household>> Handle(
        StepDown command,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        if (
            await households.FindAsync(command.Caller.HouseholdId, cancellationToken)
            is not { } household
        )
            return Result.Fail<Household>(new NoSuchHousehold());
        if (!household.IsOwnedBy(command.Caller.AccountId))
            return Result.Fail<Household>(new NotAnOwner());
        if (
            !household.HasOtherOwner(command.Caller.AccountId)
            || !await households.StepDownAsync(
                household.Id,
                command.Caller.AccountId,
                cancellationToken
            )
        )
            return Result.Fail<Household>(new LastOwner());

        return Result.Ok(household.SteppedDown(command.Caller.AccountId));
    }
}
