using KungFood.Domain.Live;
using KungFood.Repositories;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.SignalR;

internal sealed class SignalRLiveNotices(
    IHubContext<HouseholdHub> hub,
    ILogger<SignalRLiveNotices> logger
) : ILiveNotices
{
    public const string Method = "changed";

    public async Task NotifyChangedAsync(
        Guid householdId,
        LiveEntity entity,
        long version,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await hub
                .Clients.Group(HouseholdHub.GetGroupName(householdId))
                .SendAsync(
                    Method,
                    new LiveNotice(GetEntityName(entity), version),
                    CancellationToken.None
                );
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                exception,
                "A {Entity} notice for household {HouseholdId} could not be sent",
                entity,
                householdId
            );
        }
    }

    private static string GetEntityName(LiveEntity entity) =>
        entity switch
        {
            LiveEntity.ShoppingList => "shopping-list",
            LiveEntity.Pantry => "pantry",
            _ => throw new ArgumentOutOfRangeException(nameof(entity)),
        };
}
