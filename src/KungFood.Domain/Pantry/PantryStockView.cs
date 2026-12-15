namespace KungFood.Domain.Pantry;

/// <summary>A stock as it is read: with the food's name from the catalogue, or its id when the catalogue no longer has it.</summary>
public sealed record PantryStockView(PantryStock Stock, string Name);
