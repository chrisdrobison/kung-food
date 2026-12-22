using KungFood.Domain.OAuth;

namespace KungFood.Repositories;

/// <summary>The consents members gave clients, kept by the authorization server, as an account's connections.</summary>
public interface IOAuthConnectionRepository
{
    /// <summary>The account's valid connections, newest first, one per client and household.</summary>
    Task<IReadOnlyList<OAuthConnection>> ListAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Revokes the connection and its tokens, and every older consent of the same client and household. False when the account has no such connection.</summary>
    Task<bool> EndAsync(
        Guid accountId,
        Guid connectionId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Revokes every valid consent made in the household, whoever made it, and its tokens.</summary>
    Task EndAllForHouseholdAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>Revokes every authorization and token whose subject is the account, in every household.</summary>
    Task EndAllForAccountAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>Revokes the account's valid consents of the client in the household except <paramref name="keepId"/>, and their tokens.</summary>
    Task EndAllExceptAsync(
        Guid accountId,
        string clientId,
        Guid householdId,
        Guid keepId,
        CancellationToken cancellationToken = default
    );
}
