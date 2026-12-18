namespace KungFood.Application.Accounts;

/// <summary>Gives the account this password hash, replacing any it had, and clears the wrong-password count.</summary>
public sealed record SetPassword(Guid AccountId, string PasswordHash);
