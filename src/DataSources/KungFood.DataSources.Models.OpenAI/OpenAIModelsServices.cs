using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenAI;

namespace KungFood.DataSources.Models.OpenAI;

public static class OpenAIModelsServices
{
    private const string NoKey = "not-needed";

    /// <summary>Registers the OpenAI chat client from <c>Models:OpenAI</c>. With no API key it registers nothing, and the gateway reports the model as unavailable.</summary>
    public static void AddKungFoodOpenAIModels(this IHostApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(OpenAIOptions.Section).Get<OpenAIOptions>()
            ?? new OpenAIOptions();
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            return;

        builder.Services.AddSingleton<IChatClient>(_ => new PerModelChatClient(
            new OpenAIClient(
                new ApiKeyCredential(options.ApiKey),
                new OpenAIClientOptions { RetryPolicy = new ClientRetryPolicy(maxRetries: 0) }
            )
        ));
    }

    /// <summary>Registers a chat client for any OpenAI-compatible service from <c>Models:OpenAICompatible</c>. With no base address it registers nothing, and the gateway reports the model as unavailable.</summary>
    public static void AddKungFoodOpenAICompatibleModels(this IHostApplicationBuilder builder)
    {
        var options = builder
            .Configuration.GetSection(OpenAICompatibleOptions.Section)
            .Get<OpenAICompatibleOptions>()
            ?? new OpenAICompatibleOptions();
        if (
            !Uri.TryCreate(options.BaseAddress, UriKind.Absolute, out var baseAddress)
            || baseAddress.Scheme is not ("http" or "https")
        )
            return;

        builder.Services.AddSingleton<IChatClient>(_ => new PerModelChatClient(
            new OpenAIClient(
                new ApiKeyCredential(
                    string.IsNullOrWhiteSpace(options.ApiKey) ? NoKey : options.ApiKey
                ),
                new OpenAIClientOptions
                {
                    Endpoint = baseAddress,
                    RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
                }
            )
        ));
    }
}
