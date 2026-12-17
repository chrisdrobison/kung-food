using KungFood.Application.Recipes;

namespace KungFood.Interactors.Recipes;

/// <summary>What a save gives a recipe: the parts an update replaces.</summary>
internal sealed record RecipeContent(
    string? Title,
    IReadOnlyList<IngredientGroupDraft> IngredientGroups,
    IReadOnlyList<StepGroupDraft> StepGroups,
    RecipeFactsDraft? Facts
);
