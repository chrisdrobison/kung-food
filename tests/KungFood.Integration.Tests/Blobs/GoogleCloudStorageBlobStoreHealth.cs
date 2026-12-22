using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace KungFood.Integration.Tests.Blobs;

public class GoogleCloudStorageBlobStoreHealth
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_blob_store_check_is_healthy_when_the_bucket_exists()
    {
        var report = await CheckAsync("blobs");

        await Assert.That(report.Entries["blob-store"].Status).IsEqualTo(HealthStatus.Healthy);
    }

    [Test]
    public async Task The_blob_store_check_is_unhealthy_when_the_bucket_is_missing()
    {
        var report = await CheckAsync("no-such-bucket");

        await Assert.That(report.Entries["blob-store"].Status).IsEqualTo(HealthStatus.Unhealthy);
    }

    private async Task<HealthReport> CheckAsync(string bucket)
    {
        using var host = GoogleCloudBlobStoreHosts.CreateHost(System, bucket);
        return await host.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync();
    }
}
