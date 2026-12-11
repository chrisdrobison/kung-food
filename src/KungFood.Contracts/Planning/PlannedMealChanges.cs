using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a planned meal becomes: all three replace what is there.</summary>
/// <param name="Scale">The factor the recipe is cooked at, exact. Omitted means 1. Above 0, each part at most 1,000,000.</param>
/// <param name="EaterIds">Who is eating. Omitted means all the household's eaters. At least one, each in the household.</param>
/// <param name="Note">A short note, at most 200 characters. Omitted or blank means none.</param>
public sealed record PlannedMealChanges(
    Fraction? Scale = null,
    IReadOnlyList<Guid>? EaterIds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Note = null
);
