namespace KungFood.Domain.Accounts;

/// <summary>A person's account as the core sees it.</summary>
/// <param name="Email">Trimmed and lower-cased.</param>
public sealed record Account(Guid Id, string Email, string DisplayName);
