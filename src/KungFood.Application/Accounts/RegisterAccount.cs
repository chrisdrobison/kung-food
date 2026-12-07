using KungFood.Domain.Accounts;

namespace KungFood.Application.Accounts;

/// <summary>Creates the account a registration named, together with the passkey that was verified for it.</summary>
public sealed record RegisterAccount(Guid Id, string Email, string DisplayName, Passkey Passkey);
