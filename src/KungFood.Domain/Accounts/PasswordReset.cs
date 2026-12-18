namespace KungFood.Domain.Accounts;

/// <summary>A link that lets the person who owns an account's email choose a new password. The token it was issued with is never part of it.</summary>
public sealed record PasswordReset(
    Guid Id,
    Guid AccountId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt
);
