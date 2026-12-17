using KungFood.Domain.Households;

namespace KungFood.Application.RecipeComments;

/// <summary>Comments, as a member of the household that has the cookbook, on a recipe in it.</summary>
public sealed record CommentOnRecipe(Caller Caller, Guid CookbookId, Guid RecipeId, string? Text)
    : IHouseholdScoped;
