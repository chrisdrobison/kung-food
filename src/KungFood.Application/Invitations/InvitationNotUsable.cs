using FluentResults;

namespace KungFood.Application.Invitations;

/// <summary>Refuses an invitation token that is unknown, expired, used or revoked.</summary>
public sealed class InvitationNotUsable() : Error("the invitation token is not valid");
