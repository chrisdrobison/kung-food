namespace KungFood.Domain.Imports;

/// <summary>The steps of a draft under one heading, in the page's order. The name is null for steps outside any section.</summary>
public sealed record ImportDraftStepGroup(string? Name, IReadOnlyList<string> Steps);
