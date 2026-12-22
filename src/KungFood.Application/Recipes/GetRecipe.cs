using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

public sealed record GetRecipe(Caller Caller, Guid RecipeId) : IHouseholdScoped;
