using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Saves a recipe an assistant wrote through an access token. With no <paramref name="RecipeId"/> it makes a recipe that records the token as its source;
/// with one it replaces that recipe whole, as the editor does, and keeps its source and photo. The ingredient lines are read by code, as pasted text is.
/// </summary>
/// <param name="Version">The version the assistant read; required with <paramref name="RecipeId"/>, and a different stored version refuses the change.</param>
/// <param name="Yield">The yield in words, such as "4 servings", read by code.</param>
/// <param name="SourceUrl">An http or https address the recipe came from, kept as text and never fetched. Used only when making a recipe.</param>
public sealed record SaveRecipeFromAssistant(
    Caller Caller,
    AssistantSource Assistant,
    Guid? RecipeId,
    int? Version,
    string? Title,
    IReadOnlyList<AssistantIngredientGroup> IngredientGroups,
    IReadOnlyList<AssistantStepGroup> StepGroups,
    string? Yield = null,
    int? PrepMinutes = null,
    int? CookMinutes = null,
    int? TotalMinutes = null,
    IReadOnlyList<string>? Notes = null,
    IReadOnlyList<string>? Tags = null,
    string? SourceUrl = null
) : IHouseholdScoped;
