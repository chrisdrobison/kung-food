namespace KungFood.Domain.Recipes;

/// <summary>Which part of a recipe a search matched. A match in the title is not reported: the title is already shown.</summary>
public enum RecipeMatchKind
{
    Title,
    Ingredient,
    Step,
    Note,
    Tag,
}
