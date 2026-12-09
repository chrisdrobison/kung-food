namespace KungFood.Domain.Imports;

/// <summary>An extracted recipe with the missing parts filled from a model's answer, and which parts those were.</summary>
public sealed record GapFill(ExtractedRecipe Recipe, AiFilledParts Parts);
