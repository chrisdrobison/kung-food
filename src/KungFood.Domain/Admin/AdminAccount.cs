namespace KungFood.Domain.Admin;

/// <summary>An account as the admin Accounts list shows it.</summary>
/// <param name="CreatedAt">Null for an account made before the time was kept.</param>
/// <param name="LastSignInAt">Null until the account next signs in after the time was kept.</param>
public sealed record AdminAccount(
    Guid Id,
    string Email,
    string DisplayName,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? LastSignInAt,
    IReadOnlyList<SignInMethod> SignInMethods,
    IReadOnlyList<AdminAccountHousehold> Households,
    bool IsInstanceAdmin
);
