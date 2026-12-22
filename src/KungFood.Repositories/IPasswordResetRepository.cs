using KungFood.Domain.Accounts;

namespace KungFood.Repositories;

/// <summary>Where password reset links are kept. Only the hash of a token is stored.</summary>
public interface IPasswordResetRepository
{
    /// <summary>Keeps a new reset and spends the account's earlier unused ones, unless the account has already asked <paramref name="limit"/> times since <paramref name="since"/>. False, with nothing changed, then. Requests for one account cannot interleave, so those at the same moment are all counted.</summary>
    Task<bool> KeepAsync(
        PasswordReset reset,
        byte[] tokenHash,
        DateTimeOffset since,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>Spends the reset the token belongs to and gives its account the password, clearing the wrong-password count and any lock, in one transaction. False when the token is unknown, expired at <paramref name="now"/>, used or replaced; two calls with one token cannot both succeed.</summary>
    Task<bool> ResetPasswordAsync(
        byte[] tokenHash,
        string passwordHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );
}
