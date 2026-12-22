namespace KungFood.Application.Accounts;

/// <summary>Finds the hash for password sign-in. Fails with <see cref="NoPassword"/> when no account has this email or it has no password, and with <see cref="PasswordLocked"/> during a lock.</summary>
public sealed record FindPasswordHashByEmail(string Email);
