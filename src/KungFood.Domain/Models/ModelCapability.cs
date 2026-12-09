namespace KungFood.Domain.Models;

/// <summary>A job asked of a model. A caller names one of these, never a model.</summary>
public enum ModelCapability
{
    ExtractRecipe,
    ReadIngredientLines,

    /// <summary>Reads one recipe from the pages of a scanned PDF or from photos. Takes attachments.</summary>
    ReadRecipeFromImage,
}
