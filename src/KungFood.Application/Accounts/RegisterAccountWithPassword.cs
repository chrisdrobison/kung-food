namespace KungFood.Application.Accounts;

/// <summary>Creates the account a registration named, with the hash of its password and the household it owns.</summary>
public sealed record RegisterAccountWithPassword(
    Guid Id,
    string Email,
    string DisplayName,
    string PasswordHash
);
