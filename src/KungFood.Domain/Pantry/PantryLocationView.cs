namespace KungFood.Domain.Pantry;

/// <summary>A location as it is read: its stock by food name.</summary>
public sealed record PantryLocationView(Guid Id, string Name, IReadOnlyList<PantryStockView> Stock);
