using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class CookbookSharingMapping
{
    public static CookbookShareItem ToItem(
        this Domain.CookbookSharing.CookbookShareListing share
    ) => new(share.Id, share.CreatedAt, share.HouseholdName, share.AcceptedAt, share.ExpiresAt);

    public static CookbookShareCreated ToCreated(
        this Domain.CookbookSharing.IssuedCookbookShare issued
    ) => new(issued.Share.Id, issued.Token, issued.Share.ExpiresAt!.Value);

    public static SharedCookbookListItem ToListItem(
        this Domain.CookbookSharing.SharedCookbookListing listing
    ) =>
        new(
            listing.Id,
            listing.Name,
            listing.RecipeCount,
            listing.HouseholdName,
            listing.Description
        );

    public static SharedCookbookDetail ToDetail(
        this Domain.CookbookSharing.SharedCookbookContents contents
    ) =>
        new(
            contents.Id,
            contents.Name,
            contents.HouseholdName,
            [.. contents.Recipes.Select(r => r.ToListItem())],
            contents.Description
        );
}
