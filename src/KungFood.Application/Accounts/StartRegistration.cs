namespace KungFood.Application.Accounts;

/// <summary>
/// Checks a would-be account and names the one to create. Email and display name arrive as typed. Refuses
/// with <c>SignUpsClosed</c> when the server is invite only and there is no token, and with <c>InvitationNotUsable</c>
/// when a token is given that is not usable; it does not use the invitation.
/// </summary>
/// <param name="InvitationToken">The household invitation the person opened, if any.</param>
public sealed record StartRegistration(
    string Email,
    string DisplayName,
    string? InvitationToken = null
);
