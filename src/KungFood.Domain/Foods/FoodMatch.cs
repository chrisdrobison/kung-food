namespace KungFood.Domain.Foods;

/// <summary>A food a search found, with what of its names the search text hit.</summary>
/// <param name="Food">The food.</param>
/// <param name="MatchedName">The other name that matched best, or null when the food's own name matched as well.</param>
/// <param name="Exact">Whether the search text is one of the food's names.</param>
public sealed record FoodMatch(Food Food, string? MatchedName, bool Exact);
