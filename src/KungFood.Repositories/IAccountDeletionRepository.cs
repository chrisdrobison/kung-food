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
    /// In one transaction, under the lock the first admin's grant takes, checks in order <see cref="AdminChange.NoSuchAccount"/>, <see cref="AdminChange.EmailMismatch"/> (<paramref name="email"/> trimmed, ignoring case) and <see cref="AdminChange.LastAdmin"/>, and only then writes:
    /// marks each household the account alone belongs to as suspended and being deleted, makes the member who joined earliest the owner of each household whose only owner it was, ends the account's OAuth grants and tokens, deletes the account and records <c>account-deleted</c>.
    /// </summary>
    Task<AccountDeletion> DeleteAsync(
        Guid actorId,
        Guid accountId,
        string email,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
