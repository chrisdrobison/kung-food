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

    /// <summary>Suspends or resumes the household and records it in the same transaction. Records nothing when it is already as asked; <see cref="AdminChange.NoSuchHousehold"/> when there is no such household.</summary>
    Task<AdminChange> SetSuspendedAsync(
        Guid adminId,
        Guid householdId,
        bool suspended,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
