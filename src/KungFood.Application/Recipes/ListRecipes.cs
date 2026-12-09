using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Lists the recipes in the caller's household. With <paramref name="Search"/> (trimmed; blank means no search) it lists only
/// the recipes that match it, best first.
/// </summary>
public sealed record ListRecipes(Caller Caller, string? Search = null) : IHouseholdScoped;
