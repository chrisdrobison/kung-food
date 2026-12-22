namespace KungFood.Domain.Admin;

/// <summary>What granting or revoking an account's admin, or disabling or enabling the account, did.</summary>
public enum AdminActionResult
{
    /// <summary>The account's admin changed and the action was recorded.</summary>
    Changed,

    /// <summary>The account was already as asked: nothing changed and nothing was recorded.</summary>
    Unchanged,

    NoSuchAccount,

    NoSuchHousehold,

    /// <summary>The account is the only enabled admin left, so its admin was kept or it was not disabled.</summary>
    LastAdmin,

    /// <summary>An admin asked to disable their own account, so nothing changed.</summary>
    OwnAccount,

    /// <summary>Only a suspended household can be deleted; nothing changed.</summary>
    NotSuspended,

    /// <summary>The name typed is not the household's name; nothing changed.</summary>
    NameMismatch,

    /// <summary>The email typed is not the account's email; nothing changed.</summary>
    EmailMismatch,
}
