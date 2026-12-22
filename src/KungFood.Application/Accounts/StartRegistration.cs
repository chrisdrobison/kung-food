namespace KungFood.Application.Accounts;

/// <summary>Checks a would-be account and names the one to create. The invitation is checked but not used.</summary>
/// <param name="InvitationToken">The household invitation or sign-up invite the person opened, if any.</param>
public sealed record StartRegistration(
    string Email,
    string DisplayName,
    string? InvitationToken = null
);
