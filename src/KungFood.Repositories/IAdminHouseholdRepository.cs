using KungFood.Domain.Admin;
using KungFood.Domain.Models;
using KungFood.Domain.Storage;

namespace KungFood.Repositories;

/// <summary>The households of the whole server, read for an instance admin: names, counts and spend, never what is inside one.</summary>
public interface IAdminHouseholdRepository
{
    /// <summary>
    /// One page of the households whose name or a member's email contains <paramref name="search"/>, taken literally. A page past the end
    /// is empty with the true total.
    /// </summary>
    Task<AdminHouseholdPage> ListAsync(
        string search,
        AdminHouseholdSort sort,
        int page,
        int pageSize,
        UsageMonth month,
        decimal defaultBudgetUsd,
        StorageQuota defaultQuota,
        CancellationToken cancellationToken = default
    );

    /// <summary>Finds one household as <see cref="ListAsync"/> lists it, suspended and being deleted ones included; null when there is none.</summary>
    Task<AdminHousehold?> FindAsync(
        Guid householdId,
        UsageMonth month,
        decimal defaultBudgetUsd,
        StorageQuota defaultQuota,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Marks a suspended household as being deleted when <paramref name="name"/> is its name exactly. One already being deleted answers
    /// <see cref="AdminActionResult.Unchanged"/>.
    /// </summary>
    Task<AdminActionResult> RequestDeletionAsync(
        Guid householdId,
        string name,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whether the household's row is still there and marked as being deleted.</summary>
    Task<bool> IsDeletingAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a household marked as being deleted, with everything that belongs to it, and records it. <see
    /// cref="AdminActionResult.NoSuchHousehold"/> when it is gone or not marked.
    /// </summary>
    Task<AdminActionResult> DeleteAsync(
        Guid adminId,
        string? adminEmail,
        Guid householdId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Suspends or resumes the household and records it in the same transaction. Records nothing when it is already as asked; <see cref="AdminActionResult.NoSuchHousehold"/> when there is no such household or it is being deleted.</summary>
    Task<AdminActionResult> SetSuspendedAsync(
        Guid adminId,
        Guid householdId,
        bool suspended,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
