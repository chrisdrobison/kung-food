namespace KungFood.Domain.Admin;

/// <summary>What granting or revoking an account's admin did.</summary>
public enum AdminChange
{
    /// <summary>The account's admin changed and the action was recorded.</summary>
    Changed,

    /// <summary>The account was already as asked: nothing changed and nothing was recorded.</summary>
    Unchanged,

    NoSuchAccount,

    /// <summary>The account is the only admin left, so its admin was kept.</summary>
    LastAdmin,
}
