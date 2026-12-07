namespace KungFood.Domain.Invitations;

/// <summary>An accepted invitation: the household it opened, and whether the account joined it or already belonged.</summary>
public sealed record InvitationAcceptance(Guid HouseholdId, bool Joined);
