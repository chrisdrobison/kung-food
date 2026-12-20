namespace KungFood.Contracts;

/// <summary>The sign-up invites that can still be used.</summary>
/// <param name="Invites">Oldest first. Used, revoked and expired ones are left out.</param>
/// <param name="CanEmail">Whether this server sends email, so an invite's link can be emailed.</param>
public sealed record SignUpInviteList(IReadOnlyList<SignUpInviteSummary> Invites, bool CanEmail);
