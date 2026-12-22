using KungFood.Domain.CookbookActivity;

namespace KungFood.Repositories;

/// <summary>Cookbook activity, derived from recipe places, versions and comments, and what each person has seen.</summary>
public interface ICookbookActivityRepository
{
    /// <summary>
    /// What happened to the recipes now in the household's cookbook: when each was added, the saves after the first made after it was added
    /// (not a tag rename), and the comments, each kind newest first and no more than 200 of it. Only what happened at or after
    /// <paramref name="since"/> when it is given. A recipe's title is as it is now.
    /// </summary>
    Task<IReadOnlyList<CookbookHappening>> ListHappeningsAsync(
        Guid householdId,
        Guid cookbookId,
        DateTimeOffset? since,
        CancellationToken cancellationToken = default
    );

    /// <summary>When the person, in the household that is reading, last looked at each of the cookbooks, by cookbook id; a cookbook they never looked at is absent.</summary>
    Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ListSeenTimesAsync(
        Guid householdId,
        Guid accountId,
        IReadOnlyCollection<Guid> cookbookIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps that the person has seen the cookbook of <paramref name="ownerHouseholdId"/> through the time. An earlier time than the one kept changes nothing, and two at once do not fail.</summary>
    Task MarkSeenAsync(
        Guid householdId,
        Guid accountId,
        Guid ownerHouseholdId,
        Guid cookbookId,
        DateTimeOffset through,
        CancellationToken cancellationToken = default
    );
}
