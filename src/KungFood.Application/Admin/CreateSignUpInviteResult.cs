namespace KungFood.Application.Admin;

/// <summary>A sign-up invite just made. The token is shown once and never kept.</summary>
public sealed record CreateSignUpInviteResult(
    Guid Id,
    string Token,
    DateTimeOffset ExpiresAt,
    bool Emailed
);
