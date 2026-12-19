namespace KungFood.Domain.Accounts;

/// <summary>Whether an account may sign in, as an admin has left it.</summary>
public enum AccountStatus
{
    NoSuchAccount,
    Enabled,
    Disabled,
}
