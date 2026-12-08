namespace KungFood.Domain.Imports;

/// <summary>The steps of a page under one heading, in the page's order. The name is null for steps outside any section.</summary>
public sealed record ExtractedStepSection(string? Name, IReadOnlyList<string> Steps);
