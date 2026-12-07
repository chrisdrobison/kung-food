namespace KungFood.Contracts;

/// <summary>An invitation that can still be accepted. It never carries the token.</summary>
/// <param name="Id">The invitation's id.</param>
/// <param name="CreatedBy">The account id of the owner who made it.</param>
/// <param name="CreatedAt">When it was made.</param>
/// <param name="ExpiresAt">When it stops working.</param>
public sealed record InvitationSummary(
    Guid Id,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt
);
