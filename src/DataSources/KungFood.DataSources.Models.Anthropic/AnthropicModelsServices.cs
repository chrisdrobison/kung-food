using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models;
using KungFood.Domain.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Models.Anthropic;

public static class AnthropicModelsServices
{
    /// <summary>
    /// Registers what answers a household's own Anthropic key, keyed by the provider: the client it builds, over one shared
    /// <see cref="HttpClient"/>, and why a call with it failed. The server's key and base address are not used.
    /// </summary>
    public static void AddKungFoodHouseholdAnthropicModels(this IHostApplicationBuilder builder)
    {
        const HouseholdModelProvider Provider = HouseholdModelProvider.Anthropic;
        builder.Services.TryAddKeyedSingleton<HttpClient>(Provider, (_, _) =>
            new HttpClient(
                new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                }
            )
            {
                Timeout = Timeout.InfiniteTimeSpan,
            }
        );
        builder.Services.AddKeyedSingleton<Func<HouseholdModelKey, IChatClient>>(
            Provider,
            (services, _) =>
            {
                var http = services.GetRequiredKeyedService<HttpClient>(Provider);
                return key =>
                    new AnthropicClient
                    {
                        ApiKey = key.Secret!.Value,
                        AuthToken = null,
                        // Named, or the default comes from ANTHROPIC_BASE_URL.
                        BaseUrl = "https://api.anthropic.com",
                        HttpClient = http,
                        Handlers = [new KeepOwnHeadersHandler()],
                        MaxRetries = 0,
                    }.AsIChatClient();
            }
        );
        builder.Services.AddKeyedSingleton<Func<Exception, HouseholdModelKeyFault?>>(
            Provider,
            (_, _) => FindHouseholdFault
        );
    }

    private static HouseholdModelKeyFault? FindHouseholdFault(Exception exception) =>
        exception switch
        {
            AnthropicEnforcedSpendLimitReachedException
            or AnthropicContractSpendLimitReachedException => HouseholdModelKeyFault.OutOfCredit,
            AnthropicApiException failure => (int)failure.StatusCode switch
            {
                401 or 403 => HouseholdModelKeyFault.Refused,
                402 => HouseholdModelKeyFault.OutOfCredit,
                400
                    when Mentions(failure, "credit balance")
                        || Mentions(failure, "API usage limits") =>
                    HouseholdModelKeyFault.OutOfCredit,
                _ => null,
            },
            _ => null,
        };

    private static bool Mentions(AnthropicApiException failure, string words) =>
        failure.Message.Contains(words, StringComparison.OrdinalIgnoreCase);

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

        builder.Services.AddSingleton<IChatClient>(_ => Create(options.ApiKey, null));
    }

    internal static IChatClient Create(string apiKey, string? baseUrl)
    {
        var client = new AnthropicClient { ApiKey = apiKey, MaxRetries = 0 };
        return (
            baseUrl is null
                ? client
                : new AnthropicClient
                {
                    ApiKey = apiKey,
                    MaxRetries = 0,
                    BaseUrl = baseUrl,
                }
        ).AsIChatClient();
    }
}
