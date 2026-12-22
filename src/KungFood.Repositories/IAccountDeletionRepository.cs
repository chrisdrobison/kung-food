using KungFood.Domain.Admin;

namespace KungFood.Repositories;

/// <summary>Deleting an account and settling the households it belonged to.</summary>
public interface IAccountDeletionRepository
{
    /// <summary>The households the account is the only member of, or null when there is no such account.</summary>
    Task<AccountDeletionPreview?> PreviewAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Deletes the account in one transaction, handing on or marking for deletion the households it owns. Refuses, in order, an unknown
    /// account, a wrong <paramref name="email"/> and the last admin.
    /// </summary>
    Task<AccountDeletionResult> DeleteAsync(
        Guid actorId,
        Guid accountId,
        string email,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
