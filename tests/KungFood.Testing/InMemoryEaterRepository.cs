using KungFood.Domain.Eaters;
using KungFood.Repositories;

namespace KungFood.Testing;

public sealed class InMemoryEaterRepository : IEaterRepository
{
    private readonly List<(Guid HouseholdId, Eater Eater)> _kept = [];

    public void Add(Guid householdId, Eater eater)
    {
        _kept.RemoveAll(k => k.HouseholdId == householdId && k.Eater.Id == eater.Id);
        _kept.Add((householdId, eater));
    }

    public Task<IReadOnlyList<Eater>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<Eater>>([
            .. _kept
                .Where(k => k.HouseholdId == householdId)
                .Select(k => k.Eater)
                .OrderBy(e => e.Id),
        ]);

    public Task<Eater?> FindAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _kept
                .Where(k => k.HouseholdId == householdId && k.Eater.Id == eaterId)
                .Select(k => k.Eater)
                .FirstOrDefault()
        );

    public Task SaveAsync(
        Guid householdId,
        Eater eater,
        CancellationToken cancellationToken = default
    )
    {
        Add(householdId, eater);
        return Task.CompletedTask;
    }

    public Task<bool> RemoveAsync(
        Guid householdId,
        Guid eaterId,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            _kept.RemoveAll(k => k.HouseholdId == householdId && k.Eater.Id == eaterId) > 0
        );
}
