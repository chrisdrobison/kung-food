namespace KungFood.Contracts;

/// <summary>Sets or changes the signed-in account's password.</summary>
/// <param name="CurrentPassword">The password it has now. Needed only when it has one.</param>
/// <param name="NewPassword">12 to 128 characters, counted as typed.</param>
public sealed record PasswordChange(string? CurrentPassword, string? NewPassword);
