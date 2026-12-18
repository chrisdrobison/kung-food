namespace KungFood.Application.Accounts;

/// <summary>Spends a reset link's token and gives its account this password hash, in one step.</summary>
public sealed record ResetPassword(string Token, string PasswordHash);
