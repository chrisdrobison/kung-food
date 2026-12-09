using Amazon;
using Amazon.BedrockRuntime;
using Amazon.Runtime;
using Amazon.Runtime.CredentialManagement;
using AWS.Bedrock.MEAI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Models.Bedrock;

public static class BedrockModelsServices
{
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
