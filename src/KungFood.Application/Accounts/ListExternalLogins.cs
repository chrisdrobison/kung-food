namespace KungFood.Application.Accounts;

/// <summary>Reads the external logins of an account, oldest first.</summary>
public sealed record ListExternalLogins(Guid AccountId);
