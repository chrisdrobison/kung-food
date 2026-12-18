namespace KungFood.Domain.Accounts;

/// <summary>A new reset with its plain token, which exists only in this value and goes into one email.</summary>
public sealed record IssuedPasswordReset(PasswordReset Reset, string Token);
