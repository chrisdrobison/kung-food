using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class CookbookActivityMapping
{
    public static CookbookActivityCountItem ToItem(
        this Domain.CookbookActivity.CookbookActivityCount count
    ) => new(count.CookbookId, count.NewCount);

    public static CookbookActivityEntryItem ToItem(
        this Domain.CookbookActivity.CookbookActivityEntryView view
    ) =>
        new(
            Enum.Parse<CookbookActivityKind>(view.Entry.Kind.ToString()),
            view.Entry.RecipeId,
            view.Entry.RecipeTitle,
            view.Entry.At,
            view.IsNew,
            view.PersonName,
            view.HouseholdName,
            view.Entry.Comment
        );
}
