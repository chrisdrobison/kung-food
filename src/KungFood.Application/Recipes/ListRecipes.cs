using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Lists the recipes in the caller's household. With <paramref name="Search"/> (trimmed; blank means no search) it lists only
/// the recipes that match it, best first. With <paramref name="Tags"/> (labels; at most <see cref="Domain.Recipes.RecipeTags.FilterMax"/>) only the
/// recipes that have every one of them, compared by <see cref="Domain.Recipes.TagKey"/>; a search then runs within those.
/// With <paramref name="CookbookId"/> only the recipes in that cookbook; a cookbook the household does not have is refused as
/// <see cref="Cookbooks.NoSuchCookbook"/>.
/// </summary>
public sealed record ListRecipes(
    Caller Caller,
    string? Search = null,
    IReadOnlyList<string>? Tags = null,
    Guid? CookbookId = null
) : IHouseholdScoped;
