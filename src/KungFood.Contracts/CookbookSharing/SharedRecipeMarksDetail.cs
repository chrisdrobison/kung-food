using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a recipe of another household's cookbook is to the person and household reading it.</summary>
/// <param name="IsNew">Another household added it since the person last looked at the cookbook's activity. Only the newest 50 entries of the activity count.</param>
/// <param name="CommentCount">How many comments it has in this cookbook.</param>
/// <param name="FoodConflicts">The eaters of the household that reads who do not eat a food of the recipe's own lines. Empty when none.</param>
/// <param name="SavedAs">The household's newest copy of the recipe. Absent when it has none.</param>
public sealed record SharedRecipeMarksDetail(
    bool IsNew,
    int CommentCount,
    IReadOnlyList<RecipeFoodConflictDetail> FoodConflicts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? SavedAs = null
);
