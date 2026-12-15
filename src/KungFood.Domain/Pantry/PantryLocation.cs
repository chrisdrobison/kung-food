namespace KungFood.Domain.Pantry;

/// <summary>A place the household keeps food, named by the household, with the stock in it. A food is in a location at most once.</summary>
public sealed record PantryLocation(Guid Id, string Name, IReadOnlyList<PantryStock> Stock);
