namespace KungFood.Web.PublicPages;

/// <summary>A recipe on the cookbook page.</summary>
public sealed record RecipeCardView(string Title, string Href, PhotoView? Photo);
