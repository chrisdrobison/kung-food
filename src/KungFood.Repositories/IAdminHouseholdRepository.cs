using KungFood.Domain.Admin;
using KungFood.Domain.Models;
using KungFood.Domain.Storage;

namespace KungFood.Repositories;

/// <summary>The households of the whole server, read for an instance admin: names, counts and spend, never what is inside one.</summary>
public interface IAdminHouseholdRepository
{
    /// <summary>One page of the households whose name or any member's email contains <paramref name="search"/>, ignoring case and reading <c>%</c>, <c>_</c> and <c>\</c> literally (all of them when it is empty), in the order of <paramref name="sort"/>. <paramref name="defaultBudgetUsd"/> is the budget of a household with none of its own, and <paramref name="defaultQuota"/> its storage quota. A page past the end is empty with the true total.</summary>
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

    /// <summary>Marks a suspended household as being deleted, when <paramref name="name"/> is its name exactly, in one transaction with the job message the caller sends. Checks in order: <see cref="AdminChange.NoSuchHousehold"/>, <see cref="AdminChange.NotSuspended"/>, <see cref="AdminChange.NameMismatch"/>. A household already being deleted answers <see cref="AdminChange.Unchanged"/> and nothing else changes.</summary>
    Task<AdminChange> RequestDeletionAsync(
        Guid householdId,
        string name,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whether the household's row is still there and marked as being deleted.</summary>
    Task<bool> IsDeletingAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>In one transaction: ends the OAuth grants made in the household, deletes its row (and so everything that belongs to it) and records <c>household-deleted</c> with its member count and stored bytes, by the admin of <paramref name="adminEmail"/> (looked up when null). <see cref="AdminChange.NoSuchHousehold"/> and nothing recorded when the row is already gone or not marked as being deleted.</summary>
    Task<AdminChange> DeleteAsync(
        Guid adminId,
        string? adminEmail,
        Guid householdId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Suspends or resumes the household and records it in the same transaction. Records nothing when it is already as asked; <see cref="AdminChange.NoSuchHousehold"/> when there is no such household or it is being deleted.</summary>
    Task<AdminChange> SetSuspendedAsync(
        Guid adminId,
        Guid householdId,
        bool suspended,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
