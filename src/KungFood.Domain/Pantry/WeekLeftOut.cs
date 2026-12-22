namespace KungFood.Domain.Pantry;

/// <summary>
/// What the pantry keeps off a week's shopping list: the ids of the lines left out of each recipe, those of the recipes it links to
/// among them, and the foods on hand among them, once each, in the order the week first uses them. Staples are left out and not named.
/// </summary>
public sealed record WeekLeftOut(
    IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> LineIds,
    IReadOnlyList<LeftOutFood> Foods
)
{
    public static WeekLeftOut Nothing { get; } =
        new(new Dictionary<Guid, IReadOnlySet<Guid>>(), []);
}
