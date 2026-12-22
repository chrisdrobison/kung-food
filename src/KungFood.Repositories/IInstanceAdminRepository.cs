using KungFood.Domain.Admin;

namespace KungFood.Repositories;

/// <summary>Where the accounts with authority over the whole server are kept.</summary>
public interface IInstanceAdminRepository
{
    /// <summary>Whether the account is an instance admin.</summary>
    Task<bool> IsAdminAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>How many accounts are instance admins.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken = default);

    /// <summary>Makes the account an admin, granted by <paramref name="adminId"/>, and records it in the same transaction. Records nothing when the account already is one or does not exist.</summary>
    Task<AdminActionResult> GrantAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Takes admin from the account and records it in the same transaction, under the lock the first admin's grant takes, so two admins revoking each other leave one. Refuses when the account is the last enabled admin; records nothing when it is not an admin or does not exist.</summary>
    Task<AdminActionResult> RevokeAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Disables the account and records it in the same transaction, under the lock the first admin's grant takes. Refuses an unknown account, the admin's own account, and an enabled admin when no other enabled admin remains; records nothing when the account is already disabled.</summary>
    Task<AdminActionResult> DisableAccountAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Enables the account and records it in the same transaction. Refuses an unknown account; records nothing when the account is already enabled.</summary>
    Task<AdminActionResult> EnableAccountAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
