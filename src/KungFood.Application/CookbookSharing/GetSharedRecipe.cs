using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>Reads a recipe of a cookbook another household shares, as <c>SharedRecipe</c> allows, with foods the caller's household does not eat marked.</summary>
public sealed record GetSharedRecipe(Caller Caller, Guid CookbookId, Guid RecipeId)
    : IHouseholdScoped;
