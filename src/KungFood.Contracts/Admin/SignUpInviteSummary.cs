namespace KungFood.Contracts;

/// <summary>An open sign-up invite. Its token is never shown again.</summary>
/// <param name="Id">The invite's id.</param>
/// <param name="Email">The one email that may use it; null for anyone.</param>
/// <param name="MadeBy">The display name of the admin who made it.</param>
/// <param name="CreatedAt">When it was made.</param>
/// <param name="ExpiresAt">When it stops working.</param>
public sealed record SignUpInviteSummary(
    Guid Id,
    string? Email,
    string MadeBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt
);
