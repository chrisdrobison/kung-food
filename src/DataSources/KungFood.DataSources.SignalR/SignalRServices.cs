using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.SignalR;

/// <summary>Registers in-memory SignalR and the notices port over it: one instance, no backplane.</summary>
public static class SignalRServices
{
    public static void AddKungFoodSignalR(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<IHouseholdNotices, SignalRHouseholdNotices>();
    }
}
