using System.Globalization;
using System.Text;

namespace KungFood.Domain.Recipes;

/// <summary>
/// What makes two tag labels the same tag: the label lower-cased and without accents. The aggregate's duplicate check,
/// the stored key, the filter and the suggestions all use this one function.
/// </summary>
public static class TagKey
{
    public static string Of(string label)
    {
        var folded = new StringBuilder();
        foreach (var c in (RecipeTags.Clean(label) ?? "").Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                folded.Append(c);
        return folded.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }
}
