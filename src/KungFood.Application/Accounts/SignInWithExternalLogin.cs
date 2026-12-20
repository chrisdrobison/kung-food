namespace KungFood.Application.Accounts;

/// <summary>
/// Finds the account that owns an external login, or starts one, with its first household, for a
/// person who has none. The login is keyed on <paramref name="Subject"/>, never on the email. A new account
/// follows the same sign-up rules as <c>RegisterAccount</c>; an existing one ignores the token.
/// </summary>
/// <param name="Provider">The provider's name.</param>
/// <param name="Subject">The provider's stable identifier for the person.</param>
/// <param name="Email">The email the provider reported, if any.</param>
/// <param name="EmailVerified">Whether the provider vouches for that email.</param>
/// <param name="DisplayName">The name the provider reported, if any.</param>
/// <param name="InvitationToken">The household invitation or sign-up invite the person opened, if any.</param>
public sealed record SignInWithExternalLogin(
    string Provider,
    string Subject,
    string? Email,
    bool EmailVerified,
    string? DisplayName,
    string? InvitationToken = null
);
