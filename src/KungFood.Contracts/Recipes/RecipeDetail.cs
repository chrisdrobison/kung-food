using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A recipe with its groups, lines and steps in the order they were given.</summary>
/// <param name="Id">The recipe's id.</param>
/// <param name="Title">The recipe's name.</param>
/// <param name="CreatedAt">When it was created.</param>
/// <param name="UpdatedAt">When it was last changed; the same as <c>createdAt</c> until the first update.</param>
/// <param name="Version">Starts at 1 and goes up by one on every update. An update sends the version it started from.</param>
/// <param name="IngredientGroups">The ingredient groups in order.</param>
/// <param name="StepGroups">The step groups in order.</param>
/// <param name="Provenance">Where the recipe came from. Null for a recipe written by hand.</param>
/// <param name="Photo">The recipe's photo, kept beside the recipe and not part of its versions. Absent when it has none.</param>
/// <param name="Yield">What the recipe makes. Absent when it has no yield.</param>
/// <param name="PrepMinutes">Preparation time in whole minutes. Absent when none.</param>
/// <param name="CookMinutes">Cooking time in whole minutes. Absent when none.</param>
/// <param name="TotalMinutes">Total time in whole minutes. Absent when none; a view may show prep plus cook instead, but that sum is never stored.</param>
/// <param name="Notes">Plain-text notes in order. Absent when none.</param>
/// <param name="Tags">The recipe's tags as they were typed, in order. Absent when none. Two labels that differ only in case or accents are the same tag.</param>
/// <param name="FoodConflicts">Foods on the recipe's lines that an eater of the household does not eat: allergies first, then foods avoided, by food then eater name. Only the catalogue's matches count, so an empty list is not a promise that the recipe is safe. Present on a read of the recipe, empty when there is none; absent in the answer to a create, update, restore or photo change.</param>
/// <param name="HouseholdAvoidsFoods">Whether any eater of the household has a food they do not eat, so the page can say what its warnings cannot promise. Present with `foodConflicts`.</param>
/// <param name="CookLog">What the recipe's cook log comes to: when it was last cooked, how many times, each eater's latest verdict. Not part of the recipe's versions. Absent when it was never cooked.</param>
/// <param name="CopiedFrom">Whose recipe this is a copy of. Absent for a recipe that is not a copy, and always absent on a recipe read from a shared cookbook.</param>
public sealed record RecipeDetail(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Version,
    IReadOnlyList<IngredientGroupDetail> IngredientGroups,
    IReadOnlyList<StepGroupDetail> StepGroups,
    RecipeProvenanceDetail? Provenance = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipePhotoDetail? Photo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        YieldDetail? Yield = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PrepMinutes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? CookMinutes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        int? TotalMinutes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<string>? Notes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<string>? Tags = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        CookLogSummaryDetail? CookLog = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        IReadOnlyList<RecipeFoodConflictDetail>? FoodConflicts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        bool? HouseholdAvoidsFoods = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        RecipeCopyOriginDetail? CopiedFrom = null
);
