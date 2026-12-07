namespace KungFood.Domain.Invitations;

/// <summary>An offer to join a household. The token it was issued with is never part of it.</summary>
public sealed record Invitation(
    Guid Id,
    Guid HouseholdId,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt
)
{
    public bool IsOpenAt(DateTimeOffset moment) => moment < ExpiresAt;
}
