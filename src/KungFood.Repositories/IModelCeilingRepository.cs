using KungFood.Domain.Admin;
using KungFood.Domain.Models;

namespace KungFood.Repositories;

/// <summary>Where the server-wide monthly model ceiling is kept, and what every household has spent against it.</summary>
public interface IModelCeilingRepository
{
    /// <summary>The saved ceiling in US dollars; null when none is saved.</summary>
    Task<decimal?> SavedAsync(CancellationToken cancellationToken = default);

    /// <summary>Keeps the ceiling, or clears it when <paramref name="usd"/> is null, and records who did it at <paramref name="at"/> in the same transaction. Returns <see cref="AdminChange.Unchanged"/>, recording nothing, when it is already as asked.</summary>
    Task<AdminChange> SetAsync(
        Guid adminId,
        decimal? usd,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>What every household's model calls cost in <paramref name="month"/>, in US dollars.</summary>
    Task<decimal> SpendAsync(UsageMonth month, CancellationToken cancellationToken = default);
}
