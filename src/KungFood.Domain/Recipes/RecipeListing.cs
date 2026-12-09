using KungFood.Domain.RecipePhotos;

namespace KungFood.Domain.Recipes;

/// <summary>What a list of recipes shows of each one: <paramref name="Photo"/> is the recipe's photo when it has one.</summary>
public sealed record RecipeListing(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    RecipePhoto? Photo = null
);
