namespace KungFood.Web.PublicPages;

/// <summary>The web app's <c>recipeCovers.json</c>: the words that name each drawing, the colours a plate or a pot borrows, and the drawings.</summary>
internal sealed record CoverData(
    Dictionary<string, string> Words,
    IReadOnlyList<string> Borrowed,
    Dictionary<string, CoverShapes> Drawings
);
