namespace KungFood.Domain.Admin;

/// <summary>The households an instance admin should look at, the most pressing first.</summary>
/// <param name="Households">At most <see cref="Size"/> of them.</param>
/// <param name="Total">How many there are before the cut.</param>
public sealed record HouseholdsToCheck(IReadOnlyList<HouseholdUse> Households, int Total)
{
    public const int Size = 10;
}
