using KungFood.Domain.Live;

namespace KungFood.Repositories;

/// <summary>
/// Tells the household's connected devices that something changed so they read it again. The notice carries no data, only what
/// changed and the version it is now at. A notice that cannot be sent is dropped: it never fails the change it follows.
/// </summary>
public interface ILiveNotices
{
    Task NotifyChangedAsync(
        Guid householdId,
        LiveEntity entity,
        long version,
        CancellationToken cancellationToken = default
    );
}
