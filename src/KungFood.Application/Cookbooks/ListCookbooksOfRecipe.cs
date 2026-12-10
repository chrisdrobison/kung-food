using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Lists the cookbooks of the caller's household that hold a recipe.</summary>
public sealed record ListCookbooksOfRecipe(Caller Caller, Guid RecipeId) : IHouseholdScoped;
