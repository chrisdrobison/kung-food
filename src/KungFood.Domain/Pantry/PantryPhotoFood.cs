namespace KungFood.Domain.Pantry;

/// <summary>A catalogue food proposed from a photo, and the location of the pantry that already stocks it, if any.</summary>
public sealed record PantryPhotoFood(string FoodId, string Name, Guid? StockedIn);
