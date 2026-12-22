using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>
/// A kind of meal a preference is about: a recipe tag (<paramref name="Tag"/>, by its <see cref="TagKey"/>), a protein group among
/// the matched lines (<paramref name="Group"/>), or a meal with no meat, poultry or seafood.
/// </summary>
public sealed record MealKind(MealKindType Type, string? Tag = null, FoodCategory? Group = null)
{
    public static readonly MealKind Meatless = new(MealKindType.Meatless);

    public static MealKind FromTag(string tag) => new(MealKindType.Tag, tag);

    public static MealKind FromGroup(FoodCategory group) => new(MealKindType.Group, null, group);

    private static readonly FoodCategory[] Meats =
    [
        FoodCategory.Meat,
        FoodCategory.Poultry,
        FoodCategory.Seafood,
    ];

    public bool Matches(MealProfile profile) =>
        Type switch
        {
            MealKindType.Tag => profile.Tags.Contains(TagKey.BuildTagKey(Tag!)),
            MealKindType.Group => profile.Groups.Contains(Group!.Value),
            _ => !Meats.Any(profile.Groups.Contains),
        };

    /// <summary>Whether the kind names what it needs: a tag with a label, or a protein group.</summary>
    public bool Fits =>
        Type switch
        {
            MealKindType.Tag => RecipeTags.Clean(Tag) is not null,
            MealKindType.Group => Group is { } g && WeekProposalScoring.ProteinGroups.Contains(g),
            _ => true,
        };
}
