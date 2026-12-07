namespace KungFood.Application.Accounts;

/// <summary>Checks a would-be account and names the one to create. Email and display name arrive as typed.</summary>
public sealed record StartRegistration(string Email, string DisplayName);
