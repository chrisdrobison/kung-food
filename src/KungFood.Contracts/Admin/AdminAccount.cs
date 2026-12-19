namespace KungFood.Contracts;

/// <summary>An account in the admin Accounts list.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Email">Lower-cased.</param>
/// <param name="DisplayName">What the household calls them.</param>
/// <param name="CreatedAt">When the account was made; null when that was not kept, for an account made before it was.</param>
/// <param name="LastSignInAt">When the account last signed in; null when it has not since the time was kept.</param>
/// <param name="SignInMethods">How the account can sign in, in the order passkey, password, google.</param>
/// <param name="Households">The households the account belongs to.</param>
/// <param name="IsInstanceAdmin">Whether the account has authority over the whole server.</param>
public sealed record AdminAccount(
    Guid Id,
    string Email,
    string DisplayName,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? LastSignInAt,
    IReadOnlyList<AdminSignInMethod> SignInMethods,
    IReadOnlyList<AdminAccountHousehold> Households,
    bool IsInstanceAdmin
);
