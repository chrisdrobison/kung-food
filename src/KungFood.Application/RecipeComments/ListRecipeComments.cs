using KungFood.Domain.Households;

namespace KungFood.Application.RecipeComments;

/// <summary>Reads the comments on a recipe of the caller's household, one part for each of its cookbooks that holds the recipe and is shared or has comments on it.</summary>
public sealed record ListRecipeComments(Caller Caller, Guid RecipeId) : IHouseholdScoped;
