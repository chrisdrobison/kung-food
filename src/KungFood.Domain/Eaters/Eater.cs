using KungFood.Domain.Households;

namespace KungFood.Domain.Eaters;

/// <summary>
/// Someone who eats in a household. <paramref name="AccountId"/> is set for a member, whose id is their account id,
/// and null for an eater with no login.
/// </summary>
public sealed record Eater(
    Guid Id,
    string Name,
    Guid? AccountId,
    IReadOnlyList<DietaryFlag> DietaryFlags
)
{
    public bool IsMember => AccountId is not null;

    /// <summary>The foods the eater does not eat. At most <see cref="EaterFoodRules.MaxPerEater"/>, each food once.</summary>
    public IReadOnlyList<EaterFoodExclusion> FoodExclusions { get; init; } = [];

    /// <summary>A member as an eater, with the flags and foods kept for them or none.</summary>
    public static Eater FromMember(Member member, Eater? kept) =>
        new(member.AccountId, member.DisplayName, member.AccountId, kept?.DietaryFlags ?? [])
        {
            FoodExclusions = kept?.FoodExclusions ?? [],
        };
}
