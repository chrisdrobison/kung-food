using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>Lists the saves of one recipe in the caller's household, newest first.</summary>
public sealed record ListRecipeVersions(Caller Caller, Guid RecipeId) : IHouseholdScoped;
