namespace KungFood.Domain.Imports;

/// <summary>Method steps a model copied from under one heading. The heading is null for steps under none.</summary>
public sealed record PageGapsStepGroup(string? Heading, IReadOnlyList<string>? Steps);
