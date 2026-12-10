using KungFood.Domain.Text;

namespace KungFood.Domain.Recipes;

/// <summary>
/// What makes two tag labels the same tag: the label lower-cased and without accents. The aggregate's duplicate check,
/// the stored key, the filter and the suggestions all use this one function.
/// </summary>
public static class TagKey
{
    public static string Of(string label) => TextKey.Of(label);
}
