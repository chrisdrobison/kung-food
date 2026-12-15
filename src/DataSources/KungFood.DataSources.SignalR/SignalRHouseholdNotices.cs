using KungFood.Domain.Live;
using KungFood.Repositories;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.SignalR;

internal sealed class SignalRHouseholdNotices(
    IHubContext<HouseholdHub> hub,
    ILogger<SignalRHouseholdNotices> logger
) : IHouseholdNotices
{
    public const string Method = "changed";

    public async Task ChangedAsync(
        Guid householdId,
        LiveEntity entity,
        long version,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await hub
                .Clients.Group(HouseholdHub.GroupOf(householdId))
                .SendAsync(Method, new LiveNotice(NameOf(entity), version), CancellationToken.None);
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

    private static string NameOf(LiveEntity entity) =>
        entity switch
        {
            LiveEntity.ShoppingList => "shopping-list",
            LiveEntity.Pantry => "pantry",
            _ => throw new ArgumentOutOfRangeException(nameof(entity)),
        };
}
