using KungFood.Domain.Households;

namespace KungFood.Application.RecipeComments;

/// <summary>Deletes a comment on a recipe of a shared cookbook, as the one who wrote it.</summary>
public sealed record DeleteSharedRecipeComment(
    Caller Caller,
    Guid CookbookId,
    Guid RecipeId,
    Guid CommentId
) : IHouseholdScoped;
