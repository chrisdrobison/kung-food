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
            [.. contents.Cookbook.Sections.Select(x => x.ToItem())],
            contents.Cookbook.Description
        );

    public static CookbookSectionItem ToItem(this Domain.Cookbooks.CookbookSection section) =>
        new(section.Id, section.Name, section.RecipeIds);

    public static IReadOnlyList<Domain.Cookbooks.CookbookSectionOrder> ToDomain(
        this CookbookOrder order
    ) =>
        [
            .. (order.Sections ?? []).Select(x => new Domain.Cookbooks.CookbookSectionOrder(
                x.Id,
                x.RecipeIds ?? []
            )),
        ];

    public static CookbookSectionSuggestions ToSuggestions(
        this IReadOnlyList<Domain.Cookbooks.SuggestedSection> sections
    ) =>
        new([
            .. sections.Select(x => new SuggestedCookbookSection(x.SectionId, x.Name, x.RecipeIds)),
        ]);

    public static IReadOnlyList<Domain.Cookbooks.SuggestedSection> ToDomain(
        this AcceptedCookbookSections accepted
    ) =>
        [
            .. (accepted.Sections ?? []).Select(x => new Domain.Cookbooks.SuggestedSection(
                x.SectionId,
                x.Name ?? "",
                x.RecipeIds ?? []
            )),
        ];

    public static CookbookDuplicates ToDuplicates(
        this IReadOnlyList<Domain.Cookbooks.DuplicateGroup> groups
    ) =>
        new([
            .. groups.Select(g => new CookbookDuplicateGroup(
                g.RecipeIds,
                [.. g.Reasons.Select(r => Enum.Parse<CookbookDuplicateReason>(r.ToString()))]
            )),
        ]);

    public static CookbookTagSuggestions ToSuggestions(
        this IReadOnlyList<Domain.Cookbooks.SuggestedTag> tags
    ) =>
        new([
            .. tags.Select(x => new SuggestedCookbookTag(
                x.Label,
                x.IsNew,
                [.. x.Recipes.Select(r => new SuggestedTagRecipe(r.Id, r.Title))]
            )),
        ]);

    public static IReadOnlyList<Domain.Cookbooks.AcceptedTag> ToDomain(
        this AcceptedCookbookTags accepted
    ) =>
        [
            .. (accepted.Tags ?? []).Select(x => new Domain.Cookbooks.AcceptedTag(
                x.Label ?? "",
                x.RecipeIds ?? []
            )),
        ];
}
