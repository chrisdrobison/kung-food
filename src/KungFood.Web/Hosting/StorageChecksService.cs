using KungFood.Application.Storage;
using Wolverine;

namespace KungFood.Web.Hosting;

/// <summary>Sends RunStorageChecks at start and every hour, so a server restarted often still reconciles once a day.</summary>
internal sealed class StorageChecksService(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<StorageChecksService> log
) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(Every, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope
                    .ServiceProvider.GetRequiredService<IMessageBus>()
                    .InvokeAsync(new SendDueStorageChecks(), stoppingToken);
            }
            catch (Exception problem) when (problem is not OperationCanceledException)
            {
                log.LogWarning(
                    problem,
                    "The storage checks failed; they are tried again in an hour."
                );
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
