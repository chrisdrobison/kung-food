namespace KungFood.Domain.Pantry;

/// <summary>What can stand in for a food: the catalogue foods to use together, and the sentences saying how.</summary>
public sealed record Substitute(string Replaces, IReadOnlyList<string> With, string How);
