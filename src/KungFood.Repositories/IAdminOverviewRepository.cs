using KungFood.Domain.Admin;
using KungFood.Domain.Models;

namespace KungFood.Repositories;

/// <summary>What the admin Overview counts across every household. It reads counts and sums only, never a name or anything inside a household.</summary>
public interface IAdminOverviewRepository
{
    /// <summary>Accounts, households (not being deleted), the bytes in the stored-file ledger, and the model spend in <paramref name="month"/>.</summary>
    Task<AdminOverviewCounts> GetCountsAsync(
        UsageMonth month,
        CancellationToken cancellationToken = default
    );
}
