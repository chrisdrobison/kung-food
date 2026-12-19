using KungFood.Domain.Admin;

namespace KungFood.Repositories;

/// <summary>Where the accounts with authority over the whole server are kept.</summary>
public interface IInstanceAdminRepository
{
    /// <summary>Whether the account is an instance admin.</summary>
    Task<bool> IsAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>How many accounts are instance admins.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken = default);

    /// <summary>Makes the account an admin, granted by <paramref name="adminId"/>, and records it in the same transaction. Records nothing when the account already is one or does not exist.</summary>
    Task<AdminChange> GrantAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Takes admin from the account and records it in the same transaction, under the lock the first admin's grant takes, so two admins revoking each other leave one. Refuses when the account is the last admin; records nothing when it is not one or does not exist.</summary>
    Task<AdminChange> RevokeAsync(
        Guid adminId,
        Guid accountId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
