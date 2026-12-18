namespace KungFood.Domain.Pantry;

/// <summary>A to-buy line of a recipe as the model is asked about it: its number in the list sent, the line and the catalogue food it is for.</summary>
public sealed record SubstituteLine(int Number, Guid LineId, string FoodId);
