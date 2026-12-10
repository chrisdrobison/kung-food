using Microsoft.AspNetCore.SignalR;

namespace KungFood.DataSources.SignalR;

/// <summary>
/// The connection a device holds while the app is open. It has no methods a client can call: on connect it joins the group of the
/// household its route names, and the server only ever sends to that group. Who may connect is the edge's policy, not this class's.
/// </summary>
internal sealed class HouseholdHub : Hub
{
    public static string GroupOf(Guid householdId) => $"household:{householdId:N}";

    public override async Task OnConnectedAsync()
    {
        if (
            Context.GetHttpContext()?.Request.RouteValues["householdId"]?.ToString() is { } route
            && Guid.TryParse(route, out var householdId)
        )
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupOf(householdId));
        else
            Context.Abort();

        await base.OnConnectedAsync();
    }
}
