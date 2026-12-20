using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>
/// An estimate of what a recipe holds, worked out from USDA averages for the foods on its ingredient lines and the weights the weight view uses.
/// A line is counted when its food has USDA nutrients and the line has a weight; a range counts at its low end and a line linking another recipe is not counted.
/// </summary>
/// <param name="Basis">One serving, or the whole recipe when its yield has no amount.</param>
/// <param name="Servings">The yield's amount (the low end of a range) the nutrition is divided by. Absent when the basis is `recipe`.</param>
/// <param name="Counted">How many ingredient lines are in the nutrition.</param>
/// <param name="Lines">How many ingredient lines the recipe has.</param>
/// <param name="NotCounted">The ids of the lines that are not counted.</param>
/// <param name="Nutrients">The nutrients that at least one counted food has a value for, in the order of a label.</param>
public sealed record NutritionDetail(
    NutritionBasis Basis,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Fraction? Servings,
    int Counted,
    int Lines,
    IReadOnlyList<Guid> NotCounted,
    IReadOnlyList<NutrientDetail> Nutrients
);
