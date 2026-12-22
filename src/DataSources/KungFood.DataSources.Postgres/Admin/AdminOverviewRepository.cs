using KungFood.Domain.Admin;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class AdminOverviewRepository(KungFoodDbContext db) : IAdminOverviewRepository
{
    public async Task<AdminOverviewCounts> GetCountsAsync(
        UsageMonth month,
        CancellationToken cancellationToken = default
    )
    {
        var start = month.Start;
        var end = month.End;
        var households = db.Households.IgnoreQueryFilters().Where(h => h.DeletingAt == null);
        return new AdminOverviewCounts(
            await db.Accounts.CountAsync(cancellationToken),
            await db.Accounts.CountAsync(a => a.DisabledAt != null, cancellationToken),
            await households.CountAsync(cancellationToken),
            await households.CountAsync(h => h.SuspendedAt != null, cancellationToken),
            await db
                .StoredBlobs.IgnoreQueryFilters()
                .SumAsync(b => (long?)b.Bytes, cancellationToken)
                ?? 0L,
            await db
                .ModelCalls.IgnoreQueryFilters()
                .Where(c => c.At >= start && c.At < end)
                .SumAsync(c => (decimal?)c.CostUsd, cancellationToken)
                ?? 0m
        );
    }
}
