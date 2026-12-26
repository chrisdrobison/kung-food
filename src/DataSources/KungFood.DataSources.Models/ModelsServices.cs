using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.Models;

/// <summary>
/// Registers the model gateway, the monthly budget and the routing table, bound from the <c>Models</c> section.
/// The gateway uses the <see cref="IChatClient"/> a provider library registered, or says the model is unavailable, and builds a
/// household's own client from the factories those libraries register.
/// </summary>
public static class ModelsServices
{
    public static void AddKungFoodModels(this IHostApplicationBuilder builder)
    {
        var options = ModelsOptions.From(builder.Configuration);
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(new ModelBudget(options.MonthlyCapUsd));
        builder.Services.AddSingleton<IModelGateway>(services => new ChatClientModelGateway(
            options,
            services.GetService<IChatClient>(),
            services,
            services.GetRequiredService<ILogger<ChatClientModelGateway>>()
        ));
    }
}
