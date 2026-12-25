using KungFood.Domain.Eaters;

namespace KungFood.Domain.CookbookSharing;

/// <summary>What a recipe of a shared cookbook is to the person and household reading its list.</summary>
/// <param name="IsNew">Another household added it since the person last looked at the cookbook's activity. Only the newest 50 entries of the activity count.</param>
/// <param name="CommentCount">How many comments it has in this cookbook.</param>
/// <param name="FoodConflicts">The reading household's eaters who do not eat a food of the recipe's own lines.</param>
/// <param name="SavedAs">The reading household's newest copy of it, or null when it has none.</param>
public sealed record SharedRecipeMarks(
    bool IsNew,
    int CommentCount,
    IReadOnlyList<RecipeFoodConflict> FoodConflicts,
    Guid? SavedAs
);
