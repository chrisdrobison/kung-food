namespace KungFood.Application.Accounts;

/// <summary>
/// Creates the account a registration named, with the hash of its password. With a usable
/// <paramref name="InvitationToken"/> the account joins that household as a Member and the invitation is used;
/// without one it starts a household it owns. The same refusals as <c>StartRegistration</c>.
/// </summary>
public sealed record RegisterAccountWithPassword(
    Guid Id,
    string Email,
    string DisplayName,
    string PasswordHash,
    string? InvitationToken = null
);
