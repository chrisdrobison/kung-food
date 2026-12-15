namespace KungFood.Contracts;

/// <summary>A preference of the request with whether the proposed week meets it.</summary>
/// <param name="Kind">What it asked.</param>
/// <param name="Meal">The kind of meal, for `nights` and `day`; a tag is the household's spelling of it.</param>
/// <param name="Min">The fewest meals, for `nights`.</param>
/// <param name="Max">The most meals, for `nights`; left out when there was no limit.</param>
/// <param name="Day">The day, for `day`.</param>
/// <param name="FoodId">The catalogue food id, for `use-food` and `avoid-food`.</param>
/// <param name="FoodName">The food's name, for `use-food` and `avoid-food`.</param>
/// <param name="Met">Whether the week meets it. `avoid-food` is always met; `use-food` when a pick uses the food.</param>
/// <param name="Found">For `nights`: how many of the week's meals, planned ones and kept picks included, are of the kind.</param>
public sealed record ProposalPreferenceDetail(
    ProposalPreferenceKind Kind,
    ProposalMealKind? Meal,
    int? Min,
    int? Max,
    DateOnly? Day,
    string? FoodId,
    string? FoodName,
    bool Met,
    int? Found
);
