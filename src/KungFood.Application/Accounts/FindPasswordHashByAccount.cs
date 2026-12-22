namespace KungFood.Application.Accounts;

/// <summary>Finds the hash of the account's own password, for changing it. Fails with <see cref="NoPassword"/> or <see cref="PasswordLocked"/>.</summary>
public sealed record FindPasswordHashByAccount(Guid AccountId);
