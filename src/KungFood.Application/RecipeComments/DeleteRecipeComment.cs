using KungFood.Domain.Households;

namespace KungFood.Application.RecipeComments;

/// <summary>Deletes any comment on a recipe in a cookbook of the caller's household.</summary>
public sealed record DeleteRecipeComment(
    Caller Caller,
    Guid CookbookId,
    Guid RecipeId,
    Guid CommentId
) : IHouseholdScoped;
