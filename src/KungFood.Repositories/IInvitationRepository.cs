using KungFood.Domain.Invitations;

namespace KungFood.Repositories;

/// <summary>Where invitations are kept. Only the hash of a token is stored.</summary>
public interface IInvitationRepository
{
    /// <summary>Keeps a new invitation with the hash of its token.</summary>
    Task SaveAsync(
        Guid householdId,
        Invitation invitation,
        byte[] tokenHash,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household's invitations that are unused, not revoked and not expired at <paramref name="now"/>, oldest first.</summary>
    Task<IReadOnlyList<Invitation>> ListOpenAsync(
        Guid householdId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Withdraws an open invitation of the household; false when it has none with that id.</summary>
    Task<bool> RevokeAsync(
        Guid householdId,
        Guid invitationId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whether an invitation with this token hash is unused, not revoked and not expired at <paramref name="now"/>. Changes nothing.</summary>
    Task<bool> IsUsableAsync(
        byte[] tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Uses the invitation with this token hash and makes the account a Member of its household, in one step that only one
    /// caller can win. Null, with nothing changed, when no open invitation has the hash. An account that already belongs
    /// keeps its role and the invitation stays open. An account that used this invitation and still belongs gets its household again.
    /// </summary>
    Task<InvitationAcceptance?> AcceptAsync(
        byte[] tokenHash,
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );
}
