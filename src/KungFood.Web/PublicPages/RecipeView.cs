namespace KungFood.Web.PublicPages;

/// <summary>The recipe page. <paramref name="SourceHref"/> is set only for an http or https address.</summary>
public sealed record RecipeView(
    string Title,
    string CookbookName,
    string CookbookHref,
    PhotoView? Photo,
    DrawnCover Drawn,
    IReadOnlyList<FactView> Facts,
    IReadOnlyList<IngredientGroupView> Ingredients,
    IReadOnlyList<StepGroupView> Steps,
    IReadOnlyList<string> Notes,
    string? SourceHref,
    string? SourceHost
);
