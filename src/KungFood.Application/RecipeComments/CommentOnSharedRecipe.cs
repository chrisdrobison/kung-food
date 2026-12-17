using KungFood.Domain.Households;

namespace KungFood.Application.RecipeComments;

/// <summary>Comments on a recipe of a cookbook another household shares, as a household that may comment or edit.</summary>
public sealed record CommentOnSharedRecipe(
    Caller Caller,
    Guid CookbookId,
    Guid RecipeId,
    string? Text
) : IHouseholdScoped;
