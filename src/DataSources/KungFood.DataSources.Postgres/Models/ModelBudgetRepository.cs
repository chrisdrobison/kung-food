using System.Globalization;
using KungFood.DataSources.Postgres.Admin;
using KungFood.Domain.Admin;
using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Models;

internal sealed class ModelBudgetRepository(KungFoodDbContext db) : IModelBudgetRepository
{
    public async Task<StoredModelBudgets> GetForHouseholdAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        new(
            await db.RunInHouseholdAsync(
                householdId,
                () =>
                    db
                        .Households.AsNoTracking()
                        .Where(h => h.Id == householdId)
                        .Select(h => h.ModelBudgetUsd)
                        .FirstOrDefaultAsync(cancellationToken),
                cancellationToken
            ),
            await FindSavedDefaultAsync(cancellationToken)
        );

    public Task<decimal?> FindSavedDefaultAsync(CancellationToken cancellationToken = default) =>
        db
            .ServerSettings.AsNoTracking()
            .Where(s => s.Id == 1)
            .Select(s => s.MonthlyModelBudgetUsd)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<AdminActionResult> SetDefaultAsync(
        Guid adminId,
        decimal usd,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                await LockAsync(cancellationToken);
                var row = await db.ServerSettings.FirstOrDefaultAsync(
                    s => s.Id == 1,
                    cancellationToken
                );
                if (row?.MonthlyModelBudgetUsd == usd)
                    return AdminActionResult.Unchanged;

                if (row is null)
                    db.ServerSettings.Add(new ServerSettings { MonthlyModelBudgetUsd = usd });
                else
                    row.MonthlyModelBudgetUsd = usd;

                await RecordAsync(
                    adminId,
                    AdminActionNames.ModelBudgetDefaultSet,
                    AdminActionNames.Server,
                    Guid.Empty,
                    "Model budget",
                    FormatDollars(usd),
                    at,
                    cancellationToken
                );
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    public Task<AdminActionResult> SetHouseholdBudgetAsync(
        Guid adminId,
        Guid householdId,
        decimal? usd,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                await LockAsync(cancellationToken);
                var household = await db.Households.FirstOrDefaultAsync(
                    h => h.Id == householdId,
                    cancellationToken
                );
                if (household is null)
                    return AdminActionResult.NoSuchHousehold;
                if (household.ModelBudgetUsd == usd)
                    return AdminActionResult.Unchanged;

                household.ModelBudgetUsd = usd;
                await RecordAsync(
                    adminId,
                    usd is null
                        ? AdminActionNames.HouseholdBudgetCleared
                        : AdminActionNames.HouseholdBudgetSet,
                    AdminActionNames.Household,
                    household.Id,
                    household.Name,
                    usd is { } amount ? FormatDollars(amount) : null,
                    at,
                    cancellationToken
                );
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    /// <summary>Takes the server settings lock until the transaction ends.</summary>
    private Task LockAsync(CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({ServerSettingsRepository.Lock})",
            cancellationToken
        );

    private async Task RecordAsync(
        Guid adminId,
        string action,
        string targetKind,
        Guid targetId,
        string targetName,
        string? details,
        DateTimeOffset at,
        CancellationToken cancellationToken
    )
    {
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
                Action = action,
                TargetKind = targetKind,
                TargetId = targetId,
                TargetName = targetName,
                Details = details,
                At = at,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string FormatDollars(decimal usd) =>
        "$" + usd.ToString("0.00", CultureInfo.InvariantCulture);
}
