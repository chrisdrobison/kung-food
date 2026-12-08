using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>Reads one recipe in the caller's household.</summary>
public sealed record GetRecipe(Caller Caller, Guid RecipeId) : IHouseholdScoped;
