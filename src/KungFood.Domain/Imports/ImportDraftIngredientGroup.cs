namespace KungFood.Domain.Imports;

/// <summary>The ingredient lines of a draft under one heading. The name is null for the one unnamed group structured data gives.</summary>
public sealed record ImportDraftIngredientGroup(string? Name, IReadOnlyList<ImportDraftLine> Lines);
