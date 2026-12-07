using KungFood.Domain.Households;

namespace KungFood.Application.Invitations;

/// <summary>An owner withdraws an invitation that has not been accepted.</summary>
public sealed record RevokeInvitation(Caller Caller, Guid InvitationId) : IHouseholdScoped;
