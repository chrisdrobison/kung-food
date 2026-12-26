using System.ClientModel;
using System.ClientModel.Primitives;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using OpenAI;

namespace KungFood.DataSources.Models.OpenAI;

public static class OpenAIModelsServices
{
    private const string NoKey = "not-needed";

    /// <summary>
    /// Registers what answers a household's own key for OpenAI and for an OpenAI-compatible service, keyed by the provider: the client
    /// it builds and why a call with it failed. A compatible service's address is reached only through <see cref="IPublicWeb"/>.
    /// </summary>
    public static void AddKungFoodHouseholdOpenAIModels(this IHostApplicationBuilder builder)
    {
        builder.Services.TryAddKeyedSingleton<HttpClient>(HouseholdModelProvider.OpenAI, (_, _) =>
            CreateHouseholdHttpClient(
                new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                }
            )
        );
        builder.Services.AddKeyedSingleton<Func<HouseholdModelKey, IChatClient>>(
            HouseholdModelProvider.OpenAI,
            (services, provider) =>
            {
                var http = services.GetRequiredKeyedService<HttpClient>(provider);
                return key =>
                    CreateForHousehold(
                        key.Secret!.Value,
                        new Uri("https://api.openai.com/v1"),
                        http
                    );
            }
        );
        builder.Services.AddKeyedSingleton<Func<HouseholdModelKey, IChatClient>>(
            HouseholdModelProvider.OpenAICompatible,
            (services, _) =>
            {
                var http = CreateHouseholdHttpClient(
                    services.GetRequiredService<IPublicWeb>().CreateHandler()
                );
                return key =>
                    CreateForHousehold(key.Secret?.Value ?? NoKey, new Uri(key.Address!), http);
            }
        );
        builder.Services.AddKeyedSingleton<Func<Exception, HouseholdModelKeyFault?>>(
            HouseholdModelProvider.OpenAI,
            (_, _) => FindHouseholdFault
        );
        builder.Services.AddKeyedSingleton<Func<Exception, HouseholdModelKeyFault?>>(
            HouseholdModelProvider.OpenAICompatible,
            (services, _) =>
            {
                var web = services.GetRequiredService<IPublicWeb>();
                return exception =>
                    web.IsRefusal(exception)
                        ? HouseholdModelKeyFault.AddressNotPublic
                        : FindHouseholdFault(exception);
            }
        );
    }

    private static HttpClient CreateHouseholdHttpClient(HttpMessageHandler handler) =>
        new(handler) { Timeout = Timeout.InfiniteTimeSpan };

    private static IChatClient CreateForHousehold(string apiKey, Uri endpoint, HttpClient http) =>
        new PerModelChatClient(
            new OpenAIClient(
                new ApiKeyCredential(apiKey),
                new OpenAIClientOptions
                {
                    Endpoint = endpoint,
                    Transport = new HttpClientPipelineTransport(http),
                    RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
                }
            )
        );

    private static HouseholdModelKeyFault? FindHouseholdFault(Exception exception) =>
        exception is ClientResultException failure
            ? failure.Status switch
            {
                403 when SaysAny(failure, "limit exceeded") => HouseholdModelKeyFault.OutOfCredit,
                401 or 403 => HouseholdModelKeyFault.Refused,
                402 => HouseholdModelKeyFault.OutOfCredit,
                404 => HouseholdModelKeyFault.NotFound,
                400
                    when SaysAny(
                        failure,
                        "model_not_found",
                        "not a valid model",
                        "invalid model",
                        "invalid_model"
                    )
                        || SaysAny(failure, "model") && SaysAny(failure, "does not exist") =>
                    HouseholdModelKeyFault.NotFound,
                429 when SaysAny(failure, "insufficient_quota", "billing_not_active") =>
                    HouseholdModelKeyFault.OutOfCredit,
                _ => null,
            }
            : null;

    /// <summary>Whether the answer has any of the words. The SDK's message leaves out a body that is not in OpenAI's own shape.</summary>
    private static bool SaysAny(ClientResultException failure, params string[] words)
    {
        var said = failure.GetRawResponse()?.Content.ToString() ?? failure.Message;
        return words.Any(w => said.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Registers the OpenAI chat client from <c>Models:OpenAI</c>. With no API key it registers nothing, and the gateway reports the model as unavailable.</summary>
    public static void AddKungFoodOpenAIModels(this IHostApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(OpenAIOptions.Section).Get<OpenAIOptions>()
            ?? new OpenAIOptions();
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            return;

        builder.Services.AddSingleton<IChatClient>(_ => Create(options.ApiKey, null));
    }

    internal static IChatClient Create(string apiKey, Uri? endpoint)
    {
        var clientOptions = new OpenAIClientOptions
        {
            RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
        };
        if (endpoint is not null)
            clientOptions.Endpoint = endpoint;
        return new PerModelChatClient(
            new OpenAIClient(new ApiKeyCredential(apiKey), clientOptions)
        );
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

        builder.Services.AddSingleton<IChatClient>(_ =>
            Create(string.IsNullOrWhiteSpace(options.ApiKey) ? NoKey : options.ApiKey, baseAddress)
        );
    }
}
