namespace KungFood.Domain.Admin;

/// <summary>One page of the admin Households list.</summary>
/// <param name="Total">How many households match, across every page.</param>
public sealed record AdminHouseholdPage(
    IReadOnlyList<AdminHousehold> Households,
    int Total,
    int Page,
    int PageSize
)
{
    public const int Size = 50;
}
