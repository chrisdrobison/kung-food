using System.Globalization;
using KungFood.DataSources.Postgres.Admin;
using KungFood.Domain.Admin;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Models;

internal sealed class ModelCeilingRepository(KungFoodDbContext db) : IModelCeilingRepository
{
    public Task<decimal?> FindSavedCeilingAsync(CancellationToken cancellationToken = default) =>
        db
            .ServerSettings.AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => s.ModelCeilingUsd)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<decimal> GetTotalSpendAsync(
        UsageMonth month,
        CancellationToken cancellationToken = default
    )
    {
        var start = month.Start;
        var end = month.End;
        return await db
            .ModelCalls.IgnoreQueryFilters()
            .Where(c => c.At >= start && c.At < end)
            .SumAsync(c => (decimal?)c.CostUsd, cancellationToken)
            ?? 0m;
    }

    public Task<AdminActionResult> SetAsync(
        Guid adminId,
        decimal? usd,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock({ServerSettingsRepository.Lock})",
                    cancellationToken
                );
                var row = await db.ServerSettings.FirstOrDefaultAsync(
                    s => s.Id == 1,
                    cancellationToken
                );
                if (row?.ModelCeilingUsd == usd)
                    return AdminActionResult.Unchanged;
                if (row is null && usd is null)
                    return AdminActionResult.Unchanged;

                if (row is null)
                    db.ServerSettings.Add(new ServerSettings { ModelCeilingUsd = usd });
                else
                    row.ModelCeilingUsd = usd;

                db.AdminActions.Add(
                    new AdminAction
                    {
                        Id = Guid.NewGuid(),
                        AdminAccountId = adminId,
                        AdminEmail = await db
                            .Accounts.AsNoTracking()
                            .Where(a => a.Id == adminId)
                            .Select(a => a.Email)
                            .FirstOrDefaultAsync(cancellationToken)
                            ?? "",
                        Action = usd is null
                            ? AdminActionNames.ModelCeilingCleared
                            : AdminActionNames.ModelCeilingSet,
                        TargetKind = AdminActionNames.Server,
                        TargetId = Guid.Empty,
                        TargetName = "Model ceiling",
                        Details = usd is { } amount
                            ? "$" + amount.ToString("0.00", CultureInfo.InvariantCulture)
                            : null,
                        At = at,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return AdminActionResult.Changed;
            },
            cancellationToken
        );
}
