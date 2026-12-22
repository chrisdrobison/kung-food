using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;

namespace KungFood.Application.Cookbooks;

/// <summary>What a print page shows: the cookbook and every recipe in it in the cookbook's order, each with its photo only when that is ready.</summary>
public sealed record PrintableCookbook(Cookbook Cookbook, IReadOnlyList<Recipe> Recipes);
