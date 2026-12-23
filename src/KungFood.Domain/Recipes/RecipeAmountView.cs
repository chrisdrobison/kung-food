using System.Text.Json.Serialization;

namespace KungFood.Domain.Recipes;

/// <summary>What a recipe's amounts are shown in, as the recipe page offers it: US or metric units, or weight in grams or ounces.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<RecipeAmountView>))]
public enum RecipeAmountView
{
    Us,
    Metric,
    Grams,
    Ounces,
}
