namespace KungFood.Contracts;

/// <summary>An eater with no login to add to the household.</summary>
/// <param name="Name">What the household calls them, up to 100 characters.</param>
/// <param name="DietaryFlags">The diets and avoidances they keep. Omitted means none.</param>
public sealed record NewEater(string? Name, IReadOnlyList<DietaryFlag>? DietaryFlags);
