using System.Text;
using KungFood.Kitchen;

namespace KungFood.FoodWeights;

/// <summary>What a run did for nutrients: how many foods it read and how many of them have each nutrient.</summary>
public sealed record NutrientsReport(
    int MappedFoods,
    int FoodsWithNutrients,
    IReadOnlyDictionary<Nutrient, int> FoodsWith
)
{
    public string FormatText()
    {
        var text = new StringBuilder();
        text.Append("foods with nutrients: ").Append(FoodsWithNutrients).Append('\n');
        foreach (var nutrient in Enum.GetValues<Nutrient>())
            text.Append("foods with ")
                .Append(NutrientKeys.GetKey(nutrient))
                .Append(": ")
                .Append(FoodsWith.GetValueOrDefault(nutrient))
                .Append('\n');
        return text.ToString();
    }
}
