namespace KungFood.Application.PublicCookbooks;

/// <summary>Reads one variant of the photo of a recipe of the cookbook a public link opens, by its fixed token such as <c>640.avif</c>.</summary>
public sealed record ReadPublicRecipePhotoImage(string? Token, Guid RecipeId, string Variant);
