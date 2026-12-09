using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>Deletes a recipe of the caller's household with its history and, when it came from an import, the page that import kept.</summary>
public sealed record DeleteRecipe(Caller Caller, Guid RecipeId) : IHouseholdScoped;
