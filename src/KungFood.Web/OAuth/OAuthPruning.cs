using OpenIddict.Abstractions;

namespace KungFood.Web.OAuth;

/// <summary>Removes expired codes and tokens, and authorizations that never got a token, once a day. Codes a client never redeems would otherwise stay.</summary>
internal sealed class OAuthPruning(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<OAuthPruning> log
) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromDays(1);
    private static readonly TimeSpan Keep = TimeSpan.FromDays(14);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var threshold = clock.GetUtcNow() - Keep;
                await scope
                    .ServiceProvider.GetRequiredService<IOpenIddictTokenManager>()
                    .PruneAsync(threshold, stoppingToken);
                await scope
                    .ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>()
                    .PruneAsync(threshold, stoppingToken);
            }
            catch (Exception problem) when (problem is not OperationCanceledException)
            {
                log.LogWarning(
                    problem,
                    "Pruning the OAuth codes and tokens failed; it is tried again tomorrow."
                );
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
