namespace KungFood.Contracts;

/// <summary>The signed-in account.</summary>
/// <param name="Id">The account's id.</param>
/// <param name="Email">Lower-cased.</param>
/// <param name="DisplayName">What the household calls them.</param>
/// <param name="IsInstanceAdmin">Whether the account has authority over the whole server.</param>
public sealed record AccountSummary(
    Guid Id,
    string Email,
    string DisplayName,
    bool IsInstanceAdmin
);
