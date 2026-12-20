using KungFood.Domain.Admin;

namespace KungFood.Repositories;

/// <summary>Where sign-up invites are kept. Only the hash of a token is stored. An account claims one inside <see cref="IAccountRepository"/>'s registration.</summary>
public interface ISignUpInviteRepository
{
    /// <summary>Keeps a new invite with the hash of its token and records who made it in the same transaction.</summary>
    Task SaveAsync(
        SignUpInvite invite,
        byte[] tokenHash,
        CancellationToken cancellationToken = default
    );

    /// <summary>The invites that are unused, not revoked and not expired at <paramref name="now"/>, oldest first.</summary>
    Task<IReadOnlyList<OpenSignUpInvite>> ListOpenAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Withdraws an open invite and records who did it in the same transaction; false, recording nothing, when there is none with that id.</summary>
    Task<bool> RevokeAsync(
        Guid adminId,
        Guid inviteId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>What the invite with this token hash binds an account to, or null when it is unknown, used, revoked or expired at <paramref name="now"/>. Changes nothing.</summary>
    Task<UsableSignUpInvite?> FindUsableAsync(
        byte[] tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );
}
