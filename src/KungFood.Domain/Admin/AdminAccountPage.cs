namespace KungFood.Domain.Admin;

/// <summary>One page of the admin Accounts list.</summary>
/// <param name="Total">How many accounts match, across every page.</param>
public sealed record AdminAccountPage(
    IReadOnlyList<AdminAccount> Accounts,
    int Total,
    int Page,
    int PageSize
)
{
    public const int Size = 50;
}
