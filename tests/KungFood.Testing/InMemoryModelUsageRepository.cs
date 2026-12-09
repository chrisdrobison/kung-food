using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Testing;

public sealed class InMemoryModelUsageRepository : IModelUsageRepository
{
    private readonly object _gate = new();
    private readonly List<(Guid Household, ModelCall Call)> _calls = [];

    public IReadOnlyList<ModelCall> Calls(Guid householdId)
    {
        lock (_gate)
            return [.. _calls.Where(c => c.Household == householdId).Select(c => c.Call)];
    }

    public int Count
    {
        get
        {
            lock (_gate)
                return _calls.Count;
        }
    }

    public Task AddAsync(
        Guid householdId,
        ModelCall call,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
            _calls.Add((householdId, call));
        return Task.CompletedTask;
    }

    public Task<ModelSpend> SpendAsync(
        Guid householdId,
        UsageMonth month,
        CancellationToken cancellationToken = default
    )
    {
        lock (_gate)
        {
            var inMonth = _calls
                .Where(c => c.Household == householdId)
                .Select(c => c.Call)
                .Where(c => c.At >= month.Start && c.At < month.End)
                .ToList();
            return Task.FromResult(new ModelSpend(inMonth.Sum(c => c.CostUsd), inMonth.Count));
        }
    }
}
