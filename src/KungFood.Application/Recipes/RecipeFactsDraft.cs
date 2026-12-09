namespace KungFood.Application.Recipes;

/// <summary>The yield, times and notes a create or an update gives. Whatever is left out is none.</summary>
public sealed record RecipeFactsDraft(
    YieldDraft? Yield = null,
    int? PrepMinutes = null,
    int? CookMinutes = null,
    int? TotalMinutes = null,
    IReadOnlyList<string>? Notes = null
);
