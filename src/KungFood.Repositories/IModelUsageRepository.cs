using KungFood.Domain.Models;

namespace KungFood.Repositories;

/// <summary>Where a household's model calls are recorded. Another household's calls are never seen.</summary>
public interface IModelUsageRepository
{
    Task AddAsync(Guid householdId, ModelCall call, CancellationToken cancellationToken = default);

    /// <summary>What the household's calls came to from the start of the month up to, not including, its end.</summary>
    Task<ModelSpend> GetSpendAsync(
        Guid householdId,
        UsageMonth month,
        CancellationToken cancellationToken = default
    );
}
