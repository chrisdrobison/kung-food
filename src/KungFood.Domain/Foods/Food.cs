using KungFood.Kitchen;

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
    /// <summary>The USDA FoodData Central id of the food this one is mapped to, or null when no USDA food is clearly the same thing.</summary>
    public int? FdcId { get; init; }

    /// <summary>What common amounts of the food weigh. Empty when the food is not mapped.</summary>
    public IReadOnlyList<FoodPortion> Portions { get; init; } = [];

    /// <summary>What 100 g of the food holds, from USDA. Null when the food is not mapped.</summary>
    public FoodNutrients? Nutrients { get; init; }

    /// <summary>
    /// The measure (<c>large</c> for an egg) an amount with no size or piece word is taken to mean, when the convention is certain; null
    /// otherwise. A portion of the food has this measure.
    /// </summary>
    public string? Unsized { get; init; }

    /// <summary>How the food's amount behaves when a recipe is scaled.</summary>
    public ScaleMode ScaleMode { get; init; } = ScaleMode.Linear;

    /// <summary>The food with the household's weights for it among its portions; the weights of other foods are ignored.</summary>
    public Food WithHouseholdWeights(IEnumerable<HouseholdFoodWeight> weights) =>
        weights.Where(w => w.FoodId == Id).Select(w => w.ToWeightPortion()).ToList()
            is { Count: > 0 } own
            ? this with
            {
                Portions =
                [
                    .. HouseholdPortions
                        .Merge([.. Portions.Select(p => p.ToWeightPortion())], own)
                        .Select(FoodPortion.From),
                ],
            }
            : this;

    /// <summary>The name, then the other names.</summary>
    public IEnumerable<string> AllNames => OtherNames.Prepend(Name);
}
