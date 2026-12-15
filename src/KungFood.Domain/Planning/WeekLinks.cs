using KungFood.Domain.Foods;

namespace KungFood.Domain.Planning;

/// <summary>
/// How a recipe sits in the week it was picked for: the fresh food names it shares with the one other meal it shares the most with
/// (and that meal's day), and its protein groups that no other meal of the week has.
/// </summary>
public sealed record WeekLinks(
    IReadOnlyList<string> SharedFoods,
    DateOnly? SharedWith,
    IReadOnlyList<FoodCategory> NewGroups
)
{
    public static readonly WeekLinks None = new([], null, []);
}
