using KungFood.Domain.Households;

namespace KungFood.Domain.Accounts;

/// <summary>Where a new account's first household comes from: one it starts and owns, or the one an invitation opens, which it joins as a Member.</summary>
public sealed record FirstHousehold
{
    private FirstHousehold() { }

    /// <summary>The household the account starts, when it was not invited.</summary>
    public Household? Started { get; private init; }

    /// <summary>The SHA-256 of the invitation token the account joins by, when it was invited.</summary>
    public byte[]? InvitationHash { get; private init; }

    public static FirstHousehold Start(Household household) => new() { Started = household };

    public static FirstHousehold JoinBy(byte[] invitationHash) =>
        new() { InvitationHash = invitationHash };
}
