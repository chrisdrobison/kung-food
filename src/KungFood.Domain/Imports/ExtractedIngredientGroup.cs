namespace KungFood.Domain.Imports;

/// <summary>The ingredient lines of a page under one heading, in the page's order. The name is null for lines outside any heading.</summary>
public sealed record ExtractedIngredientGroup(string? Name, IReadOnlyList<string> Lines);
