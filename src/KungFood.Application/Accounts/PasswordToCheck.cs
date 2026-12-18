namespace KungFood.Application.Accounts;

/// <summary>The hash the transport verifies a typed password against.</summary>
public sealed record PasswordToCheck(Guid AccountId, string Hash);
