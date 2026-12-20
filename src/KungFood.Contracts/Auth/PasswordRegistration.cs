namespace KungFood.Contracts;

/// <summary>Who is registering with a password.</summary>
/// <param name="Email">The address to register under.</param>
/// <param name="DisplayName">What the household calls them.</param>
/// <param name="Password">12 to 128 characters, counted as typed.</param>
/// <param name="Invitation">The token of a household invitation, to join that household, or of a sign-up invite, to make a household of their own on an invite-only server. Leave out to start a household of their own.</param>
public sealed record PasswordRegistration(
    string? Email,
    string? DisplayName,
    string? Password,
    string? Invitation = null
);
