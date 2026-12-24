using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>One thing the meals need.</summary>
/// <param name="Text">Its name.</param>
/// <param name="Amount">What the meals' lines for it come to, exact.</param>
/// <param name="LineIds">The ids of the ingredient lines it comes from; send them as `leftOut` when adding the week to leave it off.</param>
/// <param name="FoodId">The catalogue food. Absent when the catalogue does not know it.</param>
public sealed record ThingToBuyDetail(
    string Text,
    ShoppingAmountDetail Amount,
    IReadOnlyList<Guid> LineIds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FoodId = null
);
