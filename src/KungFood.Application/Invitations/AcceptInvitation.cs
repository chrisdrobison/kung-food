namespace KungFood.Application.Invitations;

/// <summary>An account joins the household the token invites it to. It is not yet a member, so it has no caller.</summary>
public sealed record AcceptInvitation(Guid AccountId, string? Token);
