using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace KungFood.DataSources.GoogleCloudStorage;

/// <summary>Reports unready when the blob bucket is unreachable.</summary>
internal sealed class BlobStoreHealthCheck(GoogleCloudStorageBlobStore store) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await store.EnsureReachableAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception unreachable) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("the blob bucket is unreachable.", unreachable);
        }
    }
}
