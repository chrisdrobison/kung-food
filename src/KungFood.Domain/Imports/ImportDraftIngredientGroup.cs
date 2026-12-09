namespace KungFood.Domain.Imports;

/// <summary>The ingredient lines of a draft under one heading. The name is null for lines under no heading.</summary>
public sealed record ImportDraftIngredientGroup(string? Name, IReadOnlyList<ImportDraftLine> Lines);
