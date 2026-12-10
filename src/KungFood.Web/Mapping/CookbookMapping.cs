using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class CookbookMapping
{
    public static CookbookListItem ToListItem(this Domain.Cookbooks.Cookbook cookbook) =>
        new(cookbook.Id, cookbook.Name, cookbook.RecipeIds.Count, cookbook.Description);

    public static CookbookListItem ToListItem(this Domain.Cookbooks.CookbookListing listing) =>
        new(listing.Id, listing.Name, listing.RecipeCount, listing.Description);

    public static CookbookDetail ToDetail(this Domain.Cookbooks.CookbookContents contents) =>
        new(
            contents.Cookbook.Id,
            contents.Cookbook.Name,
            [.. contents.Recipes.Select(r => r.ToListItem())],
            contents.Cookbook.Description
        );
}
