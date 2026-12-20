using KungFood.Domain.Accounts;

namespace KungFood.Application.Accounts;

/// <summary>
/// Creates the account a registration named, together with the passkey that was verified for it. With a
/// usable <paramref name="InvitationToken"/> the account joins that household as a Member and the invitation is
/// used; without one it starts a household it owns. The same refusals as <c>StartRegistration</c>.
/// </summary>
public sealed record RegisterAccount(
    Guid Id,
    string Email,
    string DisplayName,
    Passkey Passkey,
    string? InvitationToken = null
);
