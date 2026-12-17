using KungFood.Domain.Households;

namespace KungFood.Application.RecipeComments;

/// <summary>Reads the comments on a recipe of a cookbook another household shares, whatever the household's role.</summary>
public sealed record ListSharedRecipeComments(Caller Caller, Guid CookbookId, Guid RecipeId)
    : IHouseholdScoped;
