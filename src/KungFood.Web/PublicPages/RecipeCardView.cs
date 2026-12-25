namespace KungFood.Web.PublicPages;

/// <summary>A recipe on the cookbook page. <paramref name="Drawn"/> shows when it has no photo.</summary>
public sealed record RecipeCardView(
    string Title,
    string Href,
    PhotoView? Photo,
    DrawnCover Drawn,
    string? Time
);
