namespace KungFood.Domain.Admin;

/// <summary>A sign-up invite that can still be used, as the admin list shows it.</summary>
/// <param name="MadeBy">The display name of the admin who made it.</param>
public sealed record OpenSignUpInvite(
    Guid Id,
    string? Email,
    string MadeBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt
);
