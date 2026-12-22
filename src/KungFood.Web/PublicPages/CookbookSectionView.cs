namespace KungFood.Web.PublicPages;

/// <summary>A section on the cookbook page: its name and its recipes in order.</summary>
public sealed record CookbookSectionView(string Name, IReadOnlyList<RecipeCardView> Cards);
