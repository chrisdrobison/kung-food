using System.Globalization;
using KungFood.Domain.Admin;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Storage;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class AdminHouseholdRepository(
    KungFoodDbContext db,
    IOAuthConnectionRepository connections
) : IAdminHouseholdRepository
{
    /// <summary>Lists households with owners, counts and spend, never their contents (ADR 0145).</summary>
    public async Task<AdminHouseholdPage> ListAsync(
        string search,
        AdminHouseholdSort sort,
        int page,
        int pageSize,
        UsageMonth month,
        decimal defaultBudgetUsd,
        StorageQuota defaultQuota,
        CancellationToken cancellationToken = default
    )
    {
        var matching = db.Households.IgnoreQueryFilters().AsNoTracking();
        if (search.Length > 0)
        {
            var pattern = $"%{EscapeLikePattern(search)}%";
            matching = matching.Where(h =>
                EF.Functions.ILike(h.Name, pattern, "\\")
                || db.HouseholdMembers.IgnoreQueryFilters()
                    .Any(m =>
                        m.HouseholdId == h.Id && EF.Functions.ILike(m.Account.Email, pattern, "\\")
                    )
            );
        }

        var total = await matching.CountAsync(cancellationToken);
        var figures = SelectFigures(matching, month);
        var ordered = sort switch
        {
            AdminHouseholdSort.Spend => figures
                .OrderByDescending(h => h.Spent)
                .ThenBy(h => h.Name)
                .ThenBy(h => h.Id),
            AdminHouseholdSort.Storage => figures
                .OrderByDescending(h => h.Stored)
                .ThenBy(h => h.Name)
                .ThenBy(h => h.Id),
            _ => figures
                .OrderBy(h => h.CreatedAt == null)
                .ThenByDescending(h => h.CreatedAt)
                .ThenBy(h => h.Name)
                .ThenBy(h => h.Id),
        };
        var rows = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new AdminHouseholdPage(
            await ReadHouseholdsAsync(rows, defaultBudgetUsd, defaultQuota, cancellationToken),
            total,
            page,
            pageSize
        );
    }

    /// <summary>Reads one household as <see cref="ListAsync"/> lists it, never its contents.</summary>
    public async Task<AdminHousehold?> FindAsync(
        Guid householdId,
        UsageMonth month,
        decimal defaultBudgetUsd,
        StorageQuota defaultQuota,
        CancellationToken cancellationToken = default
    )
    {
        var rows = await SelectFigures(
                db.Households.IgnoreQueryFilters().AsNoTracking().Where(h => h.Id == householdId),
                month
            )
            .ToListAsync(cancellationToken);
        return (
            await ReadHouseholdsAsync(rows, defaultBudgetUsd, defaultQuota, cancellationToken)
        ).SingleOrDefault();
    }

    private IQueryable<HouseholdFigures> SelectFigures(
        IQueryable<Households.Household> households,
        UsageMonth month
    )
    {
        var start = month.Start;
        var end = month.End;
        return households.Select(h => new HouseholdFigures
        {
            Id = h.Id,
            Name = h.Name,
            CreatedAt = h.CreatedAt,
            ModelBudgetUsd = h.ModelBudgetUsd,
            StorageQuotaMb = h.StorageQuotaMb,
            Suspended = h.SuspendedAt != null,
            Deleting = h.DeletingAt != null,
            Spent = db.ModelCalls.IgnoreQueryFilters()
                .Where(c => c.HouseholdId == h.Id && c.At >= start && c.At < end)
                .Sum(c => (decimal?)c.CostUsd)
                ?? 0m,
            Stored = db.StoredBlobs.IgnoreQueryFilters()
                .Where(b => b.HouseholdId == h.Id)
                .Sum(b => (long?)b.Bytes)
                ?? 0L,
        });
    }

    private async Task<IReadOnlyList<AdminHousehold>> ReadHouseholdsAsync(
        IReadOnlyList<HouseholdFigures> rows,
        decimal defaultBudgetUsd,
        StorageQuota defaultQuota,
        CancellationToken cancellationToken
    )
    {
        var ids = rows.Select(r => r.Id).ToList();
        var members = await CountByHouseholdAsync(
            db.HouseholdMembers.IgnoreQueryFilters().Select(m => m.HouseholdId),
            ids,
            cancellationToken
        );
        var eaters = await CountByHouseholdAsync(
            db.Eaters.IgnoreQueryFilters().Select(e => e.HouseholdId),
            ids,
            cancellationToken
        );
        var recipes = await CountByHouseholdAsync(
            db.Recipes.IgnoreQueryFilters().Select(r => r.HouseholdId),
            ids,
            cancellationToken
        );
        var photos = await CountByHouseholdAsync(
            db.RecipePhotos.IgnoreQueryFilters().Select(p => p.HouseholdId),
            ids,
            cancellationToken
        );
        var owners = (
            await db
                .HouseholdMembers.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(m => ids.Contains(m.HouseholdId) && m.Role == HouseholdRole.Owner)
                .Select(m => new { m.HouseholdId, m.Account.Email })
                .ToListAsync(cancellationToken)
        )
            .GroupBy(m => m.HouseholdId)
            .ToDictionary(
                g => g.Key,
                g =>
                    (IReadOnlyList<string>)[.. g.Select(m => m.Email).Order(StringComparer.Ordinal)]
            );

        return
        [
            .. rows.Select(r => new AdminHousehold(
                r.Id,
                r.Name,
                owners.GetValueOrDefault(r.Id, []),
                members.GetValueOrDefault(r.Id),
                eaters.GetValueOrDefault(r.Id),
                recipes.GetValueOrDefault(r.Id),
                photos.GetValueOrDefault(r.Id),
                r.Spent,
                r.ModelBudgetUsd ?? defaultBudgetUsd,
                r.ModelBudgetUsd is not null,
                r.CreatedAt,
                r.Suspended,
                r.Deleting,
                r.Stored,
                (
                    r.StorageQuotaMb is { } own ? StorageQuota.FromSaved(own) : defaultQuota
                ).LimitBytes,
                r.StorageQuotaMb is not null,
                defaultBudgetUsd,
                defaultQuota.LimitBytes
            )),
        ];
    }

    public Task<AdminActionResult> RequestDeletionAsync(
        Guid householdId,
        string name,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                var found = await ReadAsync(householdId, cancellationToken);
                if (found is null)
                    return AdminActionResult.NoSuchHousehold;
                if (!found.Suspended)
                    return AdminActionResult.NotSuspended;
                if (!string.Equals(found.Name, name, StringComparison.Ordinal))
                    return AdminActionResult.NameMismatch;

                var changed = await db
                    .Households.Where(h =>
                        h.Id == householdId && h.SuspendedAt != null && h.DeletingAt == null
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(h => h.DeletingAt, at),
                        cancellationToken
                    );
                if (changed > 0)
                    return AdminActionResult.Changed;

                // Not marked by this call: it was already being deleted, or was resumed meanwhile.
                return (await ReadAsync(householdId, cancellationToken))?.Deleting == true
                    ? AdminActionResult.Unchanged
                    : AdminActionResult.NotSuspended;
            },
            cancellationToken
        );

    public Task<bool> IsDeletingAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () =>
                db.Households.AnyAsync(
                    h => h.Id == householdId && h.DeletingAt != null,
                    cancellationToken
                ),
            cancellationToken
        );

    public Task<AdminActionResult> DeleteAsync(
        Guid adminId,
        string? adminEmail,
        Guid householdId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                var name = await db
                    .Households.AsNoTracking()
                    .Where(h => h.Id == householdId && h.DeletingAt != null)
                    .Select(h => h.Name)
                    .FirstOrDefaultAsync(cancellationToken);
                if (name is null)
                    return AdminActionResult.NoSuchHousehold;

                var members = await db.HouseholdMembers.CountAsync(
                    m => m.HouseholdId == householdId,
                    cancellationToken
                );
                var bytes = await db
                    .StoredBlobs.Where(b => b.HouseholdId == householdId)
                    .SumAsync(b => (long?)b.Bytes, cancellationToken)
                    ?? 0L;

                await connections.EndAllForHouseholdAsync(householdId, cancellationToken);
                // Every table of the household cascades from this row.
                if (
                    await db
                        .Households.Where(h => h.Id == householdId && h.DeletingAt != null)
                        .ExecuteDeleteAsync(cancellationToken) == 0
                )
                    return AdminActionResult.NoSuchHousehold;

                db.AdminActions.Add(
                    new AdminAction
                    {
                        Id = Guid.NewGuid(),
                        AdminAccountId = adminId,
                        AdminEmail = adminEmail
                            ?? await db
                                .Accounts.AsNoTracking()
                                .Where(a => a.Id == adminId)
                                .Select(a => a.Email)
                                .FirstOrDefaultAsync(cancellationToken)
                            ?? "",
                        Action = AdminActionNames.HouseholdDeleted,
                        TargetKind = AdminActionNames.Household,
                        TargetId = householdId,
                        TargetName = name,
                        Details = string.Create(
                            CultureInfo.InvariantCulture,
                            $"{members:N0} {(members == 1 ? "member" : "members")}, {bytes:N0} bytes freed"
                        ),
                        At = at,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    private Task<DeletionState?> ReadAsync(Guid householdId, CancellationToken cancellationToken) =>
        db
            .Households.AsNoTracking()
            .Where(h => h.Id == householdId)
            .Select(h => new DeletionState(h.Name, h.SuspendedAt != null, h.DeletingAt != null))
            .FirstOrDefaultAsync(cancellationToken);

    private sealed record DeletionState(string Name, bool Suspended, bool Deleting);

    private sealed record HouseholdFigures
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = "";
        public DateTimeOffset? CreatedAt { get; init; }
        public decimal? ModelBudgetUsd { get; init; }
        public int? StorageQuotaMb { get; init; }
        public bool Suspended { get; init; }
        public bool Deleting { get; init; }
        public decimal Spent { get; init; }
        public long Stored { get; init; }
    }

    public Task<AdminActionResult> SetSuspendedAsync(
        Guid adminId,
        Guid householdId,
        bool suspended,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdTransactionAsync(
            householdId,
            async () =>
            {
                var name = await db
                    .Households.AsNoTracking()
                    .Where(h => h.Id == householdId && h.DeletingAt == null)
                    .Select(h => h.Name)
                    .FirstOrDefaultAsync(cancellationToken);
                if (name is null)
                    return AdminActionResult.NoSuchHousehold;

                // The condition is in the update, so two admins asking at once change it, and record it, once.
                var changed = await db
                    .Households.Where(h =>
                        h.Id == householdId
                        && h.DeletingAt == null
                        && (h.SuspendedAt != null) != suspended
                    )
                    .ExecuteUpdateAsync(
                        set => set.SetProperty(h => h.SuspendedAt, suspended ? at : null),
                        cancellationToken
                    );
                if (changed == 0)
                    return AdminActionResult.Unchanged;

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
                        Action = suspended
                            ? AdminActionNames.HouseholdSuspended
                            : AdminActionNames.HouseholdResumed,
                        TargetKind = AdminActionNames.Household,
                        TargetId = householdId,
                        TargetName = name,
                        At = at,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    private static async Task<Dictionary<Guid, int>> CountByHouseholdAsync(
        IQueryable<Guid> householdIds,
        List<Guid> ids,
        CancellationToken cancellationToken
    ) =>
        await householdIds
            .Where(id => ids.Contains(id))
            .GroupBy(id => id)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

    private static string EscapeLikePattern(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
