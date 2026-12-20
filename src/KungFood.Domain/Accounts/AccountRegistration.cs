namespace KungFood.Domain.Accounts;

/// <summary>What keeping a new account did.</summary>
public enum AccountRegistration
{
    /// <summary>The account, its first sign-in method and its household were kept.</summary>
    Registered,

    /// <summary>The email or the external login is already in use. Nothing was kept.</summary>
    EmailTaken,

    /// <summary>No open invitation had the token's hash, or another account used it first. Nothing was kept.</summary>
    InvitationNotUsable,
}
