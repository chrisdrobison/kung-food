using Anthropic;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Models.Anthropic;

public static class AnthropicModelsServices
{
    /// <summary>
    /// Registers the Anthropic chat client from the <c>Models:Anthropic</c> section. With no API key it registers
    /// nothing, and the gateway reports the model as unavailable.
    /// </summary>
    public static void AddKungFoodAnthropicModels(this IHostApplicationBuilder builder)
    {
        var options = builder
            .Configuration.GetSection(AnthropicOptions.Section)
            .Get<AnthropicOptions>()
            ?? new AnthropicOptions();
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            return;

        builder.Services.AddSingleton<IChatClient>(_ =>
            new AnthropicClient { ApiKey = options.ApiKey, MaxRetries = 0 }.AsIChatClient()
        );
    }
}
