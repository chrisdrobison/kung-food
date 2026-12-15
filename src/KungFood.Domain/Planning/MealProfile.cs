using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// What a recipe brings to the week's points: its protein groups and its fresh foods (id and name), from its matched lines only.
/// </summary>
public sealed record MealProfile(
    IReadOnlySet<FoodCategory> Groups,
    IReadOnlyDictionary<string, string> Fresh
)
{
    public static readonly MealProfile None = new(
        new HashSet<FoodCategory>(),
        new Dictionary<string, string>()
    );

    public static MealProfile Of(IReadOnlyList<LineFood> lines) =>
        lines.Count == 0
            ? None
            : new MealProfile(
                lines
                    .Select(l => l.Food.Category)
                    .Where(WeekProposalScoring.ProteinGroups.Contains)
                    .ToHashSet(),
                lines
                    .Select(l => l.Food)
                    .Where(f => WeekProposalScoring.FreshCategories.Contains(f.Category))
                    .GroupBy(f => f.Id)
                    .ToDictionary(g => g.Key, g => g.First().Name)
            );
}
