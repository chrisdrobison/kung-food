namespace KungFood.Domain.Foods;

/// <summary>
/// A food the catalogue knows. <paramref name="Id"/> is a stable slug such as <c>green-onion</c>; <paramref name="OtherNames"/> are the
/// other words for it (US and UK words, spellings, common phrasings), without the plain plurals the matcher already folds.
/// </summary>
public sealed record Food(
    string Id,
    string Name,
    IReadOnlyList<string> OtherNames,
    FoodCategory Category,
    FoodAisle Aisle
)
{
    /// <summary>The name, then the other names.</summary>
    public IEnumerable<string> AllNames => OtherNames.Prepend(Name);
}
