using KungFood.Domain.AccessTokens;

namespace KungFood.Repositories;

/// <summary>Where access tokens are kept, each with only the hash of its secret.</summary>
public interface IAccessTokenRepository
{
    /// <summary>Keeps the token unless its member already has <paramref name="limit"/> in the household; false, with nothing kept, when so.</summary>
    Task<bool> AddAsync(
        Guid householdId,
        AccessToken token,
        byte[] secretHash,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>The member's tokens in the household, newest first.</summary>
    Task<IReadOnlyList<AccessToken>> ListAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the member's own token; false when they have none with that id.</summary>
    Task<bool> RevokeAsync(
        Guid householdId,
        Guid accountId,
        Guid tokenId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whose token has this secret hash, or null. Nothing else is reachable by a hash alone.</summary>
    Task<AccessTokenOwner?> FindOwnerBySecretHashAsync(
        byte[] secretHash,
        CancellationToken cancellationToken = default
    );

    /// <summary>Sets when the token was last used, unless that was already set within <paramref name="interval"/> of <paramref name="now"/>.</summary>
    Task RecordUseAsync(
        Guid householdId,
        Guid tokenId,
        DateTimeOffset now,
        TimeSpan interval,
        CancellationToken cancellationToken = default
    );
}
