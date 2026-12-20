using KungFood.Domain.Foods;

namespace KungFood.Domain.Pantry;

/// <summary>The catalogue food a scanned product is, if any, and the product's name as plain text, if it has one.</summary>
public sealed record ProductMatch(Food? Food, string? ProductName);
