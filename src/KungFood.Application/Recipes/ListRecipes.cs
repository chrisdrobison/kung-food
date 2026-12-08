using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>Lists the recipes in the caller's household.</summary>
public sealed record ListRecipes(Caller Caller) : IHouseholdScoped;
