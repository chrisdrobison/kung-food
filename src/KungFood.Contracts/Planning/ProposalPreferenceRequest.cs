namespace KungFood.Contracts;

/// <summary>One wish for the week, which the proposal keeps by points that outweigh the others.</summary>
/// <param name="Kind">What it asks; the fields below that it does not use must be left out.</param>
/// <param name="Meal">`nights` and `day`: the kind of meal.</param>
/// <param name="Min">`nights`: the fewest meals of that kind in the week, 0 to 7; 0 when left out. Meals already planned that week and kept picks count.</param>
/// <param name="Max">`nights`: the most meals of that kind in the week, at least `min` and at most 7; no limit when left out.</param>
/// <param name="Day">`day`: a day being proposed for, with no kept pick, whose pick is of that kind.</param>
/// <param name="FoodId">`use-food` and `avoid-food`: a catalogue food id.</param>
public sealed record ProposalPreferenceRequest(
    ProposalPreferenceKind Kind,
    ProposalMealKind? Meal = null,
    int? Min = null,
    int? Max = null,
    DateOnly? Day = null,
    string? FoodId = null
);
