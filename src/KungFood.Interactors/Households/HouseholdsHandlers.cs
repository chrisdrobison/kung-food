using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Repositories;
using Wolverine;
using Wolverine.Attributes;

namespace KungFood.Interactors.Households;

[WolverineHandler]
public static class HouseholdsHandlers
{
    /// <summary>Resolves the caller as a member of the household; non-members are told it does not exist.</summary>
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
    ) => Result.Ok(await households.ListForAccountAsync(query.AccountId, cancellationToken));

    public static async Task<Result<IReadOnlyList<Household>>> Handle(
        StartHouseholdIfNone command,
        IHouseholdRepository households,
        IAccountRepository accounts,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var current = await households.ListForAccountAsync(command.AccountId, cancellationToken);
        if (
            current.Count > 0
            || await accounts.FindAsync(command.AccountId, cancellationToken) is not { } account
        )
            return Result.Ok(current);

        await households.StartIfNoneAsync(
            account.Id,
            Household.CreateStartingHousehold(account, Guid.CreateVersion7(), time.GetUtcNow()),
            cancellationToken
        );
        return Result.Ok(
            await households.ListForAccountAsync(command.AccountId, cancellationToken)
        );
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

        var renamed = household.WithName(command.Name);
        if (HouseholdRules.FindNameProblem(renamed.Name) is { } problem)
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
        return Result.Ok(household.WithOwner(command.AccountId));
    }

    public static async Task<Result<Household>> Handle(
        StepDownAsOwner command,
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

        return Result.Ok(household.WithOwnerSteppedDown(command.Caller.AccountId));
    }

    public static async Task<Result<HouseholdDeletionPreview>> Handle(
        GetHouseholdDeletionPreview query,
        IHouseholdRepository households,
        IHouseholdDeletionRepository deletions,
        CancellationToken cancellationToken
    )
    {
        if (
            await households.FindAsync(query.Caller.HouseholdId, cancellationToken)
            is not { } household
        )
            return Result.Fail<HouseholdDeletionPreview>(new NoSuchHousehold());
        if (!household.IsOwnedBy(query.Caller.AccountId))
            return Result.Fail<HouseholdDeletionPreview>(new NotAnOwner());

        return await deletions.PreviewAsync(household.Id, cancellationToken) is { } preview
            ? Result.Ok(preview)
            : Result.Fail<HouseholdDeletionPreview>(new NoSuchHousehold());
    }

    public static async Task<(Result, OutgoingMessages)> Handle(
        DeleteOwnHousehold command,
        IHouseholdRepository households,
        IAccountRepository accounts,
        IHouseholdDeletionRepository deletions,
        TimeProvider time,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        if (!SignInRecency.IsRecent(command.SignedInAt, now))
            return (Result.Fail(new RecentSignInRequired()), []);
        if (
            await households.FindAsync(command.Caller.HouseholdId, cancellationToken)
                is not { } household
            || await accounts.FindAsync(command.Caller.AccountId, cancellationToken)
                is not { } owner
        )
            return (Result.Fail(new NoSuchHousehold()), []);
        if (!household.IsOwnedBy(owner.Id))
            return (Result.Fail(new NotAnOwner()), []);
        if (!string.Equals(household.Name, command.Name, StringComparison.Ordinal))
            return (Result.Fail(new HouseholdNameMismatch()), []);

        var deletedBy = string.IsNullOrWhiteSpace(owner.DisplayName)
            ? owner.Email
            : owner.DisplayName;
        return await deletions.RequestDeletionAsync(
            household.Id,
            owner.Id,
            deletedBy,
            now,
            cancellationToken
        )
            ? (Result.Ok(), [new PurgeHousehold(household.Id, owner.Id, owner.Email)])
            : (Result.Fail(new NotAnOwner()), []);
    }

    public static async Task<Result<IReadOnlyList<HouseholdDeletionNotice>>> Handle(
        ListHouseholdDeletionNotices query,
        IHouseholdDeletionNoticeRepository notices,
        CancellationToken cancellationToken
    ) => Result.Ok(await notices.ListAsync(query.AccountId, cancellationToken));

    public static async Task<Result> Handle(
        DismissHouseholdDeletionNotice command,
        IHouseholdDeletionNoticeRepository notices,
        CancellationToken cancellationToken
    )
    {
        await notices.DismissAsync(command.AccountId, command.NoticeId, cancellationToken);
        return Result.Ok();
    }
}
