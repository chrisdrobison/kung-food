using KungFood.Domain.Admin;
using KungFood.Domain.Models;

namespace KungFood.Repositories;

/// <summary>What the admin Overview counts across every household. It reads counts, sums and household names, never anything inside a household.</summary>
public interface IAdminOverviewRepository
{
    /// <summary>Accounts, households (not being deleted), the bytes in the stored-file ledger, and the model spend in <paramref name="month"/>.</summary>
    Task<AdminOverviewCounts> GetCountsAsync(
        UsageMonth month,
        CancellationToken cancellationToken = default
    );

    /// <summary>Lists every household not being deleted with its spend in <paramref name="month"/>, its stored bytes and its own limits.</summary>
    Task<IReadOnlyList<HouseholdMonthUse>> ListHouseholdUseAsync(
        UsageMonth month,
        CancellationToken cancellationToken = default
    );
}
