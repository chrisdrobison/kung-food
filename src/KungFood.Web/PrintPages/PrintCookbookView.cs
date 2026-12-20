namespace KungFood.Web.PrintPages;

/// <summary>The print page of a cookbook. <paramref name="ToggleHref"/> is the address that shows the photos when they are left out and leaves them out when they are shown.</summary>
public sealed record PrintCookbookView(
    string Name,
    string? Description,
    string Count,
    bool ShowsPhotos,
    string ToggleHref,
    IReadOnlyList<PrintContentsPart> Contents,
    IReadOnlyList<PrintRecipeView> Recipes
);
