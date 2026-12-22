using Microsoft.AspNetCore.SignalR;

namespace KungFood.DataSources.SignalR;

/// <summary>A device's connection; on connect it joins its route's household group. Clients call nothing.</summary>
internal sealed class HouseholdHub : Hub
{
    public static string GetGroupName(Guid householdId) => $"household:{householdId:N}";

    public override async Task OnConnectedAsync()
    {
        if (
            Context.GetHttpContext()?.Request.RouteValues["householdId"]?.ToString() is { } route
            && Guid.TryParse(route, out var householdId)
        )
            await Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(householdId));
        else
            Context.Abort();

        await base.OnConnectedAsync();
    }
}
