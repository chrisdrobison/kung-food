using KungFood.DataSources.Models.Anthropic;
using KungFood.DataSources.Models.Bedrock;
using KungFood.DataSources.Models.OpenAI;
using KungFood.DataSources.PageFetcher;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace KungFood.Models.Tests;

/// <summary>
/// Builds the gateway with the household factories as the web host does. A recording handler takes the place of a provider's network,
/// and an OpenAI-compatible service is reached through the real public web, which may reach loopback when a test says so.
/// </summary>
internal static class HouseholdGatewayHost
{
    public const string Key = "test-household-key-not-real";

    public const string Answer =
        """{"title":"Pancakes","ingredients":["flour","eggs"],"servings":4,"course":"Main"}""";

    public static IModelGateway Create(
        HouseholdModelProvider provider = HouseholdModelProvider.Anthropic,
        HttpMessageHandler? network = null,
        IChatClient? serverClient = null,
        CollectedLogs? logs = null,
        bool allowLoopback = true,
        params (string Key, string Value)[] settings
    ) =>
        BuildServices(provider, network, serverClient, logs, allowLoopback, settings)
            .GetRequiredService<IModelGateway>();

    /// <summary>With no network given, each provider keeps the <see cref="HttpClient"/> it really registers.</summary>
    public static IServiceProvider BuildServices(
        HouseholdModelProvider provider = HouseholdModelProvider.Anthropic,
        HttpMessageHandler? network = null,
        IChatClient? serverClient = null,
        CollectedLogs? logs = null,
        bool allowLoopback = true,
        params (string Key, string Value)[] settings
    ) =>
        GatewayHost
            .Build(
                builder =>
                {
                    if (serverClient is not null)
                        builder.Services.AddSingleton(serverClient);
                    if (logs is not null)
                        builder.Services.AddSingleton<ILoggerProvider>(logs);
                    if (network is not null)
                        builder.Services.AddKeyedSingleton(provider, new HttpClient(network));
                    builder.Services.AddSingleton(new LoopbackAccess(allowLoopback));
                    builder.AddKungFoodPageFetcher();
                    builder.AddKungFoodHouseholdAnthropicModels();
                    builder.AddKungFoodHouseholdBedrockModels();
                    builder.AddKungFoodHouseholdOpenAIModels();
                },
                settings
            )
            .Services;

    public static HouseholdModelKey MakeKey(
        HouseholdModelProvider provider,
        string? key = Key,
        string? address = null
    )
    {
        var problem = HouseholdModelKey.TryMake(
            provider,
            key is null ? null : new ModelKeySecret(key),
            provider == HouseholdModelProvider.Bedrock ? "eu-west-1" : null,
            address,
            provider is HouseholdModelProvider.OpenAI or HouseholdModelProvider.OpenAICompatible
                ? "household/model-1"
                : null,
            out var made
        );
        return made ?? throw new InvalidOperationException($"{problem!.Field} is {problem.Reason}");
    }

    public static Task<ModelOutcome<Dish>> AskDishAsync(
        this IModelGateway gateway,
        HouseholdModelKey key
    ) =>
        gateway.AskWithHouseholdKeyAsync<Dish>(
            key,
            ModelCapability.ExtractRecipe,
            "Read the recipe.",
            "Mix flour and eggs.",
            []
        );
}
