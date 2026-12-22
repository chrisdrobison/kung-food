using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// What a recipe brings to the week: its protein groups, its fresh foods (id and name), the ids of every food of its matched lines
/// and the keys of its tags.
/// </summary>
public sealed record MealProfile(
    IReadOnlySet<FoodCategory> Groups,
    IReadOnlyDictionary<string, string> Fresh,
    IReadOnlySet<string> Foods,
    IReadOnlySet<string> Tags
)
{
    public static readonly MealProfile None = new(
        new HashSet<FoodCategory>(),
        new Dictionary<string, string>(),
        new HashSet<string>(),
        new HashSet<string>()
    );

    public static MealProfile FromLines(
        IReadOnlyList<LineFood> lines,
        IReadOnlyList<string>? tags = null
    ) =>
        lines.Count == 0 && (tags is null || tags.Count == 0)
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
                    .ToDictionary(g => g.Key, g => g.First().Name),
                lines.Select(l => l.Food.Id).ToHashSet(),
                (tags ?? []).Select(TagKey.BuildTagKey).ToHashSet()
            );
}
