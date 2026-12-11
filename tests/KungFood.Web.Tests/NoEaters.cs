using KungFood.Domain.Eaters;
using KungFood.Repositories;

namespace KungFood.Web.Tests;

// Nobody keeps anything in any household: enough for the handlers that read the roster only to look for foods nobody avoids.
internal sealed class NoEaters : IEaterRepository
{
    public Task<IReadOnlyList<Eater>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<Eater>>([]);

    public Task<Eater?> FindAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<Eater?>(null);

    public Task SaveAsync(
        Guid householdId,
        Eater eater,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> RemoveAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();
}
