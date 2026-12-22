using KungFood.Domain.Accounts;

namespace KungFood.Application.Accounts;

/// <summary>
/// Creates the named account with its verified passkey, joining the invitation's household or starting one. Refuses as StartRegistration
/// does.
/// </summary>
public sealed record RegisterAccount(
    Guid Id,
    string Email,
    string DisplayName,
    Passkey Passkey,
    string? InvitationToken = null
);
