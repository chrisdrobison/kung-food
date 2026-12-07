namespace KungFood.Domain.Invitations;

/// <summary>A new invitation with its plain token, which exists only in this value and is handed over once.</summary>
public sealed record IssuedInvitation(Invitation Invitation, string Token);
