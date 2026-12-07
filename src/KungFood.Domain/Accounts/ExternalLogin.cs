namespace KungFood.Domain.Accounts;

/// <summary>An identity at an outside sign-in provider that belongs to an account.</summary>
/// <param name="Provider">The provider's name, for example <c>google</c>.</param>
/// <param name="Subject">The provider's stable identifier for the person. Never their email.</param>
/// <param name="LinkedAt">When the account gained this login.</param>
public sealed record ExternalLogin(string Provider, string Subject, DateTimeOffset LinkedAt);
