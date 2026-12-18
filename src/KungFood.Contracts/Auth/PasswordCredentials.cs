namespace KungFood.Contracts;

/// <summary>An email and password to sign in with.</summary>
/// <param name="Email">The account's email, in any case.</param>
/// <param name="Password">The password as typed.</param>
public sealed record PasswordCredentials(string? Email, string? Password);
