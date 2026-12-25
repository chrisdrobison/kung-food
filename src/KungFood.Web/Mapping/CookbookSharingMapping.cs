using KungFood.Application.CookbookSharing;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class CookbookSharingMapping
{
    public static CookbookShareItem ToItem(
        this Domain.CookbookSharing.CookbookShareListing share
    ) =>
        new(
            share.Id,
            share.CreatedAt,
            share.Role.ToContract(),
            share.HouseholdName,
            share.AcceptedAt,
            share.ExpiresAt
        );

    public static CookbookShareRole ToContract(
        this Domain.CookbookSharing.CookbookShareRole role
    ) => Enum.Parse<CookbookShareRole>(role.ToString());

    public static Domain.CookbookSharing.CookbookShareRole ToDomain(this CookbookShareRole role) =>
        Enum.Parse<Domain.CookbookSharing.CookbookShareRole>(role.ToString());

    public static UpdateSharedRecipe ToSharedCommand(
        this RecipeUpdate request,
        Domain.Households.Caller caller,
        Guid cookbookId,
        Guid recipeId
    )
    {
        var own = request.ToCommand(caller, recipeId);
        return new UpdateSharedRecipe(
            caller,
            cookbookId,
            recipeId,
            own.Version,
            own.Title,
            own.IngredientGroups,
            own.StepGroups,
            own.Facts
        );
    }

    public static CreatedCookbookShare ToCreated(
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
            listing.Colour.ToContract(),
            listing.Description,
            listing.Cover?.ToDetail()
        );

    public static SharedCookbookDetail ToDetail(
        this Domain.CookbookSharing.SharedCookbookContents contents
    ) =>
        new(
            contents.Id,
            contents.Name,
            contents.HouseholdName,
            contents.Role.ToContract(),
            [
                .. contents.Recipes.Select(r =>
                    r.ToListItem() with
                    {
                        Shared = contents.Marks[r.Id].ToDetail(),
                    }
                ),
            ],
            [.. contents.Sections.Select(x => x.ToItem())],
            contents.Colour.ToContract(),
            contents.Description,
            contents.Cover?.ToDetail()
        );

    private static SharedRecipeMarksDetail ToDetail(
        this Domain.CookbookSharing.SharedRecipeMarks marks
    ) =>
        new(
            marks.IsNew,
            marks.CommentCount,
            [.. marks.FoodConflicts.Select(c => c.ToDetail())],
            marks.SavedAs
        );
}
