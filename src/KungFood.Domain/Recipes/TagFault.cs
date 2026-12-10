namespace KungFood.Domain.Recipes;

/// <summary>What is wrong with a recipe's tags: <paramref name="Index"/> is the tag at fault, or null when it is the list.</summary>
public sealed record TagFault(int? Index, TagProblem Problem);
