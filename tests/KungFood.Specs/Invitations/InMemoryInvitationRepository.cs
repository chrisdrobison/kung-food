using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Repositories;
using KungFood.Specs.Accounts;
using KungFood.Specs.Households;

namespace KungFood.Specs.Invitations;

public sealed class InMemoryInvitationRepository(
    InMemoryHouseholdRepository households,
    InMemoryAccountRepository accounts
) : IInvitationRepository
{
    private readonly List<Kept> _kept = [];

    public IReadOnlyList<byte[]> StoredHashes => [.. _kept.Select(k => k.Hash)];

    public Task SaveAsync(
        Guid householdId,
        Invitation invitation,
        byte[] tokenHash,
        CancellationToken cancellationToken = default
    )
    {
        _kept.Add(new Kept(invitation, tokenHash));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Invitation>> ListOpenAsync(
        Guid householdId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult<IReadOnlyList<Invitation>>([
            .. _kept
                .Where(k => k.Invitation.HouseholdId == householdId && k.IsOpenAt(now))
                .Select(k => k.Invitation)
                .OrderBy(i => i.CreatedAt)
                .ThenBy(i => i.Id),
        ]);

    public Task<bool> RevokeAsync(
        Guid householdId,
        Guid invitationId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        var found = _kept.FirstOrDefault(k =>
            k.Invitation.HouseholdId == householdId
            && k.Invitation.Id == invitationId
            && k.IsOpenAt(now)
        );
        found?.Revoke();
        return Task.FromResult(found is not null);
    }

    public Task<InvitationAcceptance?> AcceptAsync(
        byte[] tokenHash,
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        var found = _kept.FirstOrDefault(k =>
            k.Hash.AsSpan().SequenceEqual(tokenHash) && k.IsOpenAt(now)
        );
        if (found is null)
            return Task.FromResult<InvitationAcceptance?>(null);

        var householdId = found.Invitation.HouseholdId;
        if (
            households
                .All.Single(h => h.Id == householdId)
                .Members.Any(m => m.AccountId == accountId)
        )
            return Task.FromResult<InvitationAcceptance?>(
                new InvitationAcceptance(householdId, false)
            );

        found.Use();
        households.Join(
            householdId,
            new Member(
                accountId,
                accounts.All.Single(a => a.Id == accountId).DisplayName,
                HouseholdRole.Member
            )
        );
        return Task.FromResult<InvitationAcceptance?>(new InvitationAcceptance(householdId, true));
    }

    private sealed class Kept(Invitation invitation, byte[] hash)
    {
        private bool _closed;

        public Invitation Invitation { get; } = invitation;

        public byte[] Hash { get; } = hash;

        public bool IsOpenAt(DateTimeOffset now) => !_closed && Invitation.IsOpenAt(now);

        public void Use() => _closed = true;

        public void Revoke() => _closed = true;
    }
}
