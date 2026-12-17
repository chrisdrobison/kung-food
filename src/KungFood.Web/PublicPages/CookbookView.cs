namespace KungFood.Web.PublicPages;

/// <summary>The cookbook page: its name, description, how many recipes it has and the recipes in order.</summary>
public sealed record CookbookView(
    string Name,
    string? Description,
    string Count,
    IReadOnlyList<CardView> Cards
);
