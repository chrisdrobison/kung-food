using Amazon.Runtime;

namespace KungFood.DataSources.Models.Bedrock;

/// <summary>Hands the AWS SDK one HttpClient, which it neither caches under another name nor disposes.</summary>
internal sealed class SharedHttpClientFactory(HttpClient client) : HttpClientFactory
{
    public override HttpClient CreateHttpClient(IClientConfig clientConfig) => client;

    public override bool UseSDKHttpClientCaching(IClientConfig clientConfig) => false;

    public override bool DisposeHttpClientsAfterUse(IClientConfig clientConfig) => false;
}
