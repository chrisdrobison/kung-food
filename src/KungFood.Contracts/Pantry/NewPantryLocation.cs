namespace KungFood.Contracts;

/// <summary>A location to add.</summary>
/// <param name="Name">1 to 40 characters once trimmed, and not the name of another location of the household ignoring case.</param>
public sealed record NewPantryLocation(string? Name);
