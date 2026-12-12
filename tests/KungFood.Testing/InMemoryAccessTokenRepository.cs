using KungFood.Domain.AccessTokens;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>Access tokens held in memory, each with only the hash of its secret.</summary>
public sealed class InMemoryAccessTokenRepository : IAccessTokenRepository
{
    private readonly Lock _lock = new();
    private readonly List<Kept> _kept = [];

    public IReadOnlyList<byte[]> StoredHashes
    {
        get
        {
            lock (_lock)
                return [.. _kept.Select(k => k.Hash)];
        }
    }

    public Task<bool> AddAsync(
        Guid householdId,
        AccessToken token,
        byte[] secretHash,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            if (
                _kept.Count(k =>
                    k.Token.HouseholdId == householdId && k.Token.AccountId == token.AccountId
                ) >= limit
            )
                return Task.FromResult(false);
            _kept.Add(new Kept(token, secretHash));
            return Task.FromResult(true);
        }
    }

    public Task<IReadOnlyList<AccessToken>> ListAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult<IReadOnlyList<AccessToken>>([
                .. _kept
                    .Where(k =>
                        k.Token.HouseholdId == householdId && k.Token.AccountId == accountId
                    )
                    .Select(k => k.Token)
                    .OrderByDescending(t => t.CreatedAt)
                    .ThenByDescending(t => t.Id),
            ]);
    }

    public Task<bool> RevokeAsync(
        Guid householdId,
        Guid accountId,
        Guid tokenId,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept.RemoveAll(k =>
                    k.Token.Id == tokenId
                    && k.Token.HouseholdId == householdId
                    && k.Token.AccountId == accountId
                ) > 0
            );
    }

    public Task<AccessTokenOwner?> FindAsync(
        byte[] secretHash,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
            return Task.FromResult(
                _kept
                    .Where(k => k.Hash.AsSpan().SequenceEqual(secretHash))
                    .Select(k => new AccessTokenOwner(
                        k.Token.Id,
                        k.Token.AccountId,
                        k.Token.HouseholdId,
                        k.Token.Permissions,
                        k.Token.Name
                    ))
                    .FirstOrDefault()
            );
    }

    public Task TouchAsync(
        Guid householdId,
        Guid tokenId,
        DateTimeOffset now,
        TimeSpan interval,
        CancellationToken cancellationToken = default
    )
    {
        lock (_lock)
        {
            var index = _kept.FindIndex(k =>
                k.Token.Id == tokenId && k.Token.HouseholdId == householdId
            );
            if (
                index >= 0
                && (_kept[index].Token.LastUsedAt is not { } last || last <= now - interval)
            )
                _kept[index] = _kept[index] with
                {
                    Token = _kept[index].Token with { LastUsedAt = now },
                };
        }
        return Task.CompletedTask;
    }

    private sealed record Kept(AccessToken Token, byte[] Hash);
}
