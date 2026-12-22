using KungFood.Domain.Text;

namespace KungFood.Domain.Recipes;

/// <summary>Makes a tag's comparison key: lower case, no accents.</summary>
public static class TagKey
{
    public static string BuildTagKey(string label) => TextKey.BuildTextKey(label);
}
