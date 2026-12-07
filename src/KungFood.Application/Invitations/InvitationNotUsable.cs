using FluentResults;

namespace KungFood.Application.Invitations;

/// <summary>Unknown, expired, used and revoked tokens are all this, so a token cannot be probed.</summary>
public sealed class InvitationNotUsable() : Error("the invitation token is not valid");
