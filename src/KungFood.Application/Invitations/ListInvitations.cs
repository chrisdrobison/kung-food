using KungFood.Domain.Households;

namespace KungFood.Application.Invitations;

/// <summary>An owner lists the household's invitations that can still be accepted.</summary>
public sealed record ListInvitations(Caller Caller) : IHouseholdScoped;
