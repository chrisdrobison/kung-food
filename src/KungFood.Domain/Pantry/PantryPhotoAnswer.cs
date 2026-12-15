namespace KungFood.Domain.Pantry;

/// <summary>What a model made of photos of a shelf: the foods it named.</summary>
public sealed record PantryPhotoAnswer(IReadOnlyList<PantryPhotoItem> Items);
