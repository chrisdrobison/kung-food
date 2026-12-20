namespace KungFood.Domain.Admin;

/// <summary>An offer to make an account and a household of its own, kept when sign-ups are invite only. The token it was issued with is never part of it.</summary>
/// <param name="Email">The one email that may use it, or null for anyone.</param>
public sealed record SignUpInvite(
    Guid Id,
    string? Email,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt
);
