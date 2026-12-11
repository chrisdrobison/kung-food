using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;

namespace KungFood.DataSources.SignalR;

/// <summary>Maps the household's connection. The pattern must hold a <c>householdId</c> route value; the caller adds the access policy.</summary>
public static class SignalREndpoints
{
    public static HubEndpointConventionBuilder MapKungFoodLive(
        this IEndpointRouteBuilder endpoints,
        string pattern
    ) =>
        endpoints.MapHub<HouseholdHub>(pattern, options =>
            options.Transports = HttpTransportType.WebSockets
        );
}
