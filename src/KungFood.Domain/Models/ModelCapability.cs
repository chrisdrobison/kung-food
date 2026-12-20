namespace KungFood.Domain.Models;

/// <summary>A job asked of a model. A caller names one of these, never a model.</summary>
public enum ModelCapability
{
    ExtractRecipe,
    ReadIngredientLines,

    /// <summary>Reads one recipe from the pages of a scanned PDF or from photos. Takes attachments.</summary>
    ReadRecipeFromImage,

    /// <summary>Reads a member's free-text wishes for a week into preferences the member then accepts.</summary>
    ReadWeekWishes,

    /// <summary>Names the foods clearly visible in one to three photos of a shelf, for the member to confirm. Takes attachments.</summary>
    ReadPantryPhoto,

    /// <summary>Reads the food lines of one to three photos of a shop receipt into plain food names, for the member to confirm. Takes attachments.</summary>
    ReadReceipt,

    /// <summary>Sorts the recipes a cookbook has in no section into its sections or new ones, for the member to accept.</summary>
    SuggestCookbookSections,

    /// <summary>Suggests tags for the recipes of a cookbook, for the member to accept.</summary>
    SuggestCookbookTags,

    /// <summary>Suggests foods on hand that could stand in for the foods a recipe has to buy, for the member to read.</summary>
    SuggestSubstitutes,
}
