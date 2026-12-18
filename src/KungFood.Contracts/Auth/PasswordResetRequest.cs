namespace KungFood.Contracts;

/// <summary>Asks for a link to set a new password to be emailed.</summary>
/// <param name="Email">The account's email, in any case.</param>
public sealed record PasswordResetRequest(string? Email);
