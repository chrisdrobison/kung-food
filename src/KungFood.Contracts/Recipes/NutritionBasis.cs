using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>What a recipe's nutrition is for.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<NutritionBasis>))]
public enum NutritionBasis
{
    /// <summary>One serving: the recipe's yield has an amount, and the nutrition is divided by it.</summary>
    [JsonStringEnumMemberName("serving")]
    Serving,

    /// <summary>The whole recipe: its yield has no amount.</summary>
    [JsonStringEnumMemberName("recipe")]
    Recipe,
}
