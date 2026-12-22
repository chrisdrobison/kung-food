using FluentResults;
using KungFood.Application.CookbookActivity;
using KungFood.Application.Cookbooks;
using KungFood.Domain.CookbookActivity;
using KungFood.Domain.Households;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.CookbookActivity;

[WolverineHandler]
public static class CookbookActivityHandlers
{
    public static async Task<Result<IReadOnlyList<CookbookActivityEntryView>>> Handle(
        GetCookbookActivity query,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        ICookbookActivityRepository activity,
        IAccountRepository accounts,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    )
    {
        var caller = query.Caller;
        var found = await FindCookbookOwnerAsync(
            caller,
            query.CookbookId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (found.IsFailed)
            return found.ToResult<IReadOnlyList<CookbookActivityEntryView>>();

        var (ownerHouseholdId, acceptedAt) = found.Value;
        var entries = CookbookActivityRules.GroupIntoEntries(
            await activity.ListHappeningsAsync(
                ownerHouseholdId,
                query.CookbookId,
                acceptedAt,
                cancellationToken
            )
        );
        var seen = await activity.ListSeenTimesAsync(
            caller.HouseholdId,
            caller.AccountId,
            [query.CookbookId],
            cancellationToken
        );
        DateTimeOffset? seenThrough = seen.TryGetValue(query.CookbookId, out var mark)
            ? mark
            : null;

        var names = new DisplayNameLookup(accounts, households, cancellationToken);
        var views = new List<CookbookActivityEntryView>();
        foreach (var entry in entries)
            views.Add(
                new CookbookActivityEntryView(
                    entry,
                    await names.ReadPersonNameAsync(entry.AccountId),
                    await names.ReadHouseholdNameAsync(entry.HouseholdId),
                    CookbookActivityRules.IsNew(entry, caller.HouseholdId, seenThrough, acceptedAt)
                )
            );

        return Result.Ok<IReadOnlyList<CookbookActivityEntryView>>(views);
    }

    public static async Task<IReadOnlyList<CookbookActivityCount>> Handle(
        CountNewCookbookActivity query,
        ICookbookShareRepository shares,
        ICookbookActivityRepository activity,
        CancellationToken cancellationToken
    )
    {
        var caller = query.Caller;
        var places =
            new List<(Guid OwnerHouseholdId, Guid CookbookId, DateTimeOffset? AcceptedAt)>();
        places.AddRange(
            (
                await shares.ListAcceptedCookbookIdsAsync(caller.HouseholdId, cancellationToken)
            ).Select(id => (caller.HouseholdId, id, (DateTimeOffset?)null))
        );
        places.AddRange(
            (await shares.ListReadableAsync(caller.HouseholdId, cancellationToken)).Select(a =>
                (a.OwnerHouseholdId, a.CookbookId, a.AcceptedAt)
            )
        );
        if (places.Count == 0)
            return [];

        var seen = await activity.ListSeenTimesAsync(
            caller.HouseholdId,
            caller.AccountId,
            [.. places.Select(p => p.CookbookId)],
            cancellationToken
        );
        var counts = new List<CookbookActivityCount>();
        foreach (var (ownerHouseholdId, cookbookId, acceptedAt) in places)
        {
            DateTimeOffset? seenThrough = seen.TryGetValue(cookbookId, out var mark) ? mark : null;
            var entries = CookbookActivityRules.GroupIntoEntries(
                await activity.ListHappeningsAsync(
                    ownerHouseholdId,
                    cookbookId,
                    acceptedAt,
                    cancellationToken
                )
            );
            counts.Add(
                new CookbookActivityCount(
                    cookbookId,
                    entries.Count(e =>
                        CookbookActivityRules.IsNew(e, caller.HouseholdId, seenThrough, acceptedAt)
                    )
                )
            );
        }

        return counts;
    }

    public static async Task<Result> Handle(
        MarkCookbookActivitySeen command,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        ICookbookActivityRepository activity,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var caller = command.Caller;
        var found = await FindCookbookOwnerAsync(
            caller,
            command.CookbookId,
            cookbooks,
            shares,
            cancellationToken
        );
        if (found.IsFailed)
            return found.ToResult();

        var now = clock.GetUtcNow();
        await activity.MarkSeenAsync(
            caller.HouseholdId,
            caller.AccountId,
            found.Value.OwnerHouseholdId,
            command.CookbookId,
            command.Through < now ? command.Through.ToUniversalTime() : now,
            cancellationToken
        );
        return Result.Ok();
    }

    /// <summary>Finds the owner of a cookbook the household has or reads; otherwise not found.</summary>
    private static async Task<
        Result<(Guid OwnerHouseholdId, DateTimeOffset? AcceptedAt)>
    > FindCookbookOwnerAsync(
        Caller caller,
        Guid cookbookId,
        ICookbookRepository cookbooks,
        ICookbookShareRepository shares,
        CancellationToken cancellationToken
    )
    {
        if (
            await cookbooks.FindAsync(caller.HouseholdId, cookbookId, cancellationToken) is not null
        )
            return Result.Ok((caller.HouseholdId, (DateTimeOffset?)null));

        return
            await shares.FindAccessAsync(caller.HouseholdId, cookbookId, cancellationToken)
                is { } access
            ? Result.Ok((access.OwnerHouseholdId, access.AcceptedAt))
            : Result.Fail<(Guid, DateTimeOffset?)>(new NoSuchCookbook());
    }
}
