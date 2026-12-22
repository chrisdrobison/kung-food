using KungFood.Domain.Households;

namespace KungFood.Domain.Accounts;

/// <summary>Where a new account's first household comes from: one it starts and owns, one it starts and owns while it claims a sign-up invite, or the one an invitation opens, which it joins as a Member.</summary>
public sealed record FirstHouseholdSource
{
    private FirstHouseholdSource() { }

    /// <summary>The household the account starts, when it did not join one.</summary>
    public Household? Started { get; private init; }

    /// <summary>The SHA-256 of the invitation token the account joins by, when it was invited.</summary>
    public byte[]? InvitationHash { get; private init; }

    /// <summary>The SHA-256 of the sign-up invite token the account claims while it starts its household, when it was invited to the server.</summary>
    public byte[]? SignUpInviteHash { get; private init; }

    public static FirstHouseholdSource Start(Household household) => new() { Started = household };

    public static FirstHouseholdSource StartBySignUpInvite(
        Household household,
        byte[] signUpInviteHash
    ) => new() { Started = household, SignUpInviteHash = signUpInviteHash };

    public static FirstHouseholdSource JoinBy(byte[] invitationHash) =>
        new() { InvitationHash = invitationHash };
}
