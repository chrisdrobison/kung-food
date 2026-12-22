using KungFood.DataSources.Models;
using KungFood.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.Models.Tests;

/// <summary>Builds the gateway as the web host does, with an optional stand-in chat client.</summary>
internal static class GatewayHost
{
    public static IModelGateway CreateGateway(
        IChatClient? client,
        params (string Key, string Value)[] settings
    ) =>
        Build(
            builder =>
            {
                if (client is not null)
                    builder.Services.AddSingleton(client);
            },
            settings
        )
            .Services.GetRequiredService<IModelGateway>();

    public static IHost Build(
        Action<IHostApplicationBuilder>? register = null,
        params (string Key, string Value)[] settings
    )
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(
            settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value))
        );
        builder.Services.AddLogging();
        builder.AddKungFoodModels();
        register?.Invoke(builder);
        return builder.Build();
    }
}
