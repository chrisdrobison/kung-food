namespace KungFood.Application.Accounts;

/// <summary>Adds an external login to an existing account, so either way in reaches the same account.</summary>
public sealed record LinkExternalLogin(Guid AccountId, string Provider, string Subject);
