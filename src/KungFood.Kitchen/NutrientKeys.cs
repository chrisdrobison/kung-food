namespace KungFood.Kitchen;

/// <summary>The camelCase key of a nutrient in the food data and the API: <c>saturatedFat</c>.</summary>
public static class NutrientKeys
{
    public static string Of(Nutrient nutrient)
    {
        var name = nutrient.ToString();
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    public static Nutrient? Find(string key) =>
        Enum.GetValues<Nutrient>().Cast<Nutrient?>().FirstOrDefault(n => Of(n!.Value) == key);
}
