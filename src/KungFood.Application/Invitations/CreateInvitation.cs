using KungFood.Domain.Households;

namespace KungFood.Application.Invitations;

/// <summary>An owner invites someone to the caller's household. The answer carries the token, once.</summary>
public sealed record CreateInvitation(Caller Caller) : IHouseholdScoped;
