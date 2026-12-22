namespace KungFood.Domain.Accounts;

/// <summary>What happened when an account's passkey or external login was asked to go.</summary>
public enum SignInMethodRemovalResult
{
    /// <summary>It was removed and the account still has another way in.</summary>
    Removed,

    /// <summary>The account has no such passkey or login, so nothing changed.</summary>
    NotFound,

    /// <summary>It is the account's only way in, so nothing changed.</summary>
    WouldLeaveNone,
}
