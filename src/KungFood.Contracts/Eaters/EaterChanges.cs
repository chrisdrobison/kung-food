namespace KungFood.Contracts;

/// <summary>What an eater becomes: both fields replace what is there.</summary>
/// <param name="Name">What the household calls them. For a member it must be their current display name.</param>
/// <param name="DietaryFlags">The diets and avoidances they keep. Omitted means none.</param>
public sealed record EaterChanges(string? Name, IReadOnlyList<DietaryFlag>? DietaryFlags);
