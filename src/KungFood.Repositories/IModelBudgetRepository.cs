using KungFood.Domain.Admin;
using KungFood.Domain.Models;

namespace KungFood.Repositories;

/// <summary>Where the monthly model budgets are kept: the server's default, and a household's own.</summary>
public interface IModelBudgetRepository
{
    /// <summary>The household's own budget and the server's saved default, in one read. Null is never saved.</summary>
    Task<StoredModelBudgets> GetForHouseholdAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The server's saved default; null when it was never saved.</summary>
    Task<decimal?> FindSavedDefaultAsync(CancellationToken cancellationToken = default);

    /// <summary>Keeps the default and records who changed it at <paramref name="at"/> in the same transaction. Returns <see cref="AdminActionResult.Unchanged"/>, recording nothing, when it is already saved.</summary>
    Task<AdminActionResult> SetDefaultAsync(
        Guid adminId,
        decimal usd,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps the household's own budget, or clears it when <paramref name="usd"/> is null, and records it in the same transaction. Returns <see cref="AdminActionResult.NoSuchHousehold"/> for an unknown household and <see cref="AdminActionResult.Unchanged"/>, recording nothing, when it is already as asked.</summary>
    Task<AdminActionResult> SetHouseholdBudgetAsync(
        Guid adminId,
        Guid householdId,
        decimal? usd,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
