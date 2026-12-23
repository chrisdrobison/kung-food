using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace KungFood.Web.Tests;

/// <summary>A health check that says when it has started, then waits until it is cancelled.</summary>
internal sealed class HeldHealthCheck : IHealthCheck
{
    private readonly TaskCompletionSource _started = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    public Task Started => _started.Task;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        _started.SetResult();
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
