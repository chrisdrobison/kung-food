namespace KungFood.Web.PrintPages;

/// <summary>The print page of one recipe. <paramref name="ToggleHref"/> is null when the recipe has no photo to show or leave out.</summary>
public sealed record PrintRecipePageView(
    bool ShowsPhotos,
    string? ToggleHref,
    PrintRecipeView Recipe
);
