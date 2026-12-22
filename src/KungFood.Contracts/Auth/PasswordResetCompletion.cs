namespace KungFood.Contracts;

/// <summary>Sets a new password with the token from an emailed link.</summary>
/// <param name="Token">The token after the <c>#</c> of the link.</param>
/// <param name="NewPassword">12 to 128 characters, counted as typed.</param>
public sealed record PasswordResetCompletion(string? Token, string? NewPassword);
