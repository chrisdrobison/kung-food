using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A list of a recipe whose order can change.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RecipePartKind
{
    /// <summary>The ingredient groups of the recipe.</summary>
    IngredientGroups,

    /// <summary>The lines of one ingredient group.</summary>
    IngredientLines,

    /// <summary>The step groups of the recipe.</summary>
    StepGroups,

    /// <summary>The steps of one step group.</summary>
    Steps,

    /// <summary>The notes of the recipe.</summary>
    Notes,
}
