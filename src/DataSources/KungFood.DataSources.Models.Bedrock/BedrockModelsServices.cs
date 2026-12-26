using Amazon;
using Amazon.BedrockRuntime;
using Amazon.Runtime;
using Amazon.Runtime.CredentialManagement;
using AWS.Bedrock.MEAI;
using KungFood.Domain.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Models.Bedrock;

public static class BedrockModelsServices
{
    /// <summary>
    /// Registers what answers a household's own Bedrock API key, keyed by the provider: the client it builds, over one shared
    /// <see cref="HttpClient"/>, and why a call with it failed. The server's AWS credentials and endpoint settings are not used.
    /// </summary>
    public static void AddKungFoodHouseholdBedrockModels(this IHostApplicationBuilder builder)
    {
        const HouseholdModelProvider Provider = HouseholdModelProvider.Bedrock;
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
                var http = new SharedHttpClientFactory(
                    services.GetRequiredKeyedService<HttpClient>(Provider)
                );
                return key =>
                    new AmazonBedrockRuntimeClient(
                        new AnonymousAWSCredentials(),
                        new AmazonBedrockRuntimeConfig
                        {
                            RegionEndpoint = RegionEndpoint.GetBySystemName(key.Region),
                            AWSTokenProvider = new StaticTokenProvider(key.Secret!.Value),
                            // Without this the SDK sends no key at all.
                            AuthSchemePreference = ["httpBearerAuth"],
                            IgnoreConfiguredEndpointUrls = true,
                            // Each of these is otherwise taken from the server's AWS settings.
                            UseFIPSEndpoint = false,
                            UseDualstackEndpoint = false,
                            ClientAppId = "",
                            HttpClientFactory = http,
                            MaxErrorRetry = 0,
                        }
                    ).AsIChatClient();
            }
        );
        builder.Services.AddKeyedSingleton<Func<Exception, HouseholdModelKeyFault?>>(
            Provider,
            (_, _) => FindHouseholdFault
        );
    }

    private static HouseholdModelKeyFault? FindHouseholdFault(Exception exception) =>
        exception is AmazonServiceException failure
            ? (int)failure.StatusCode switch
            {
                401 or 403 => HouseholdModelKeyFault.Refused,
                402 => HouseholdModelKeyFault.OutOfCredit,
                _ => null,
            }
            : null;

    /// <summary>
    /// Registers the Bedrock chat client from the <c>Models:Bedrock</c> section. Nothing is read from AWS until a call is made.
    /// With no region it registers nothing, and the gateway reports the model as unavailable.
    /// </summary>
    public static void AddKungFoodBedrockModels(this IHostApplicationBuilder builder)
    {
        var options = builder.Configuration.GetSection(BedrockOptions.Section).Get<BedrockOptions>()
            ?? new BedrockOptions();
        if (string.IsNullOrWhiteSpace(options.Region))
            return;

        builder.Services.AddSingleton<IChatClient>(
            new DeferredChatClient(() => Create(options.Region, options.Profile))
        );
    }

    internal static IChatClient CreateAt(Uri serviceUrl, AWSCredentials credentials) =>
        new AmazonBedrockRuntimeClient(
            credentials,
            new AmazonBedrockRuntimeConfig
            {
                ServiceURL = serviceUrl.ToString(),
                AuthenticationRegion = "us-east-1",
                MaxErrorRetry = 0,
            }
        ).AsIChatClient();

    private static IChatClient Create(string region, string? profile)
    {
        var config = new AmazonBedrockRuntimeConfig
        {
            RegionEndpoint = RegionEndpoint.GetBySystemName(region),
            MaxErrorRetry = 0,
        };
        if (string.IsNullOrWhiteSpace(profile))
            return new AmazonBedrockRuntimeClient(config).AsIChatClient();

        if (!new CredentialProfileStoreChain().TryGetAWSCredentials(profile, out var credentials))
            throw new InvalidOperationException($"The AWS profile '{profile}' has no credentials.");
        return new AmazonBedrockRuntimeClient(credentials, config).AsIChatClient();
    }
}
