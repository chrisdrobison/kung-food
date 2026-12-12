namespace KungFood.Domain.Recipes;

/// <summary>Where a recipe came from: a web page, text a member pasted, a file a member uploaded, or an assistant that wrote it through an access token.</summary>
public enum RecipeSourceKind
{
    Url,
    Text,
    File,
    Assistant,
}
