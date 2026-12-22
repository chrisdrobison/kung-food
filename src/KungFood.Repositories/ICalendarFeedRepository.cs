using KungFood.Domain.Calendar;

namespace KungFood.Repositories;

/// <summary>Where each household's calendar feed is kept: at most one per household, with only the hash of its secret.</summary>
public interface ICalendarFeedRepository
{
    /// <summary>The household's feed, or null when it is off.</summary>
    Task<CalendarFeed?> FindAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>Turns the feed on with the hash of its secret; false, with nothing changed, when it already is on.</summary>
    Task<bool> TurnOnAsync(
        Guid householdId,
        byte[] secretHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Replaces the hash of the secret of a feed that is on, so the old secret finds nothing at once; the feed, or null when it is off.</summary>
    Task<CalendarFeed?> ReplaceSecretAsync(
        Guid householdId,
        byte[] secretHash,
        CancellationToken cancellationToken = default
    );

    /// <summary>Turns the feed off; false when it was off.</summary>
    Task<bool> TurnOffAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>The household whose feed has this secret hash, or null. Nothing else is reachable by a hash alone.</summary>
    Task<Guid?> FindHouseholdAsync(
        byte[] secretHash,
        CancellationToken cancellationToken = default
    );
}
