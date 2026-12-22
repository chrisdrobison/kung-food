using System.Globalization;
using System.Text;

namespace KungFood.Domain.Text;

/// <summary>
/// What makes two typed labels the same label: cleaned, lower-cased and without accents. Tags and cookbook names share it.
/// </summary>
public static class TextKey
{
    /// <summary>A typed label with its edges trimmed and inner whitespace (line breaks included) collapsed to single spaces; null when nothing is left.</summary>
    public static string? Clean(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed))
            return null;

        var label = new StringBuilder();
        var gap = false;
        foreach (var c in typed.Trim())
        {
            if (char.IsWhiteSpace(c))
                gap = true;
            else
            {
                if (gap)
                    label.Append(' ');
                gap = false;
                label.Append(c);
            }
        }
        return label.ToString();
    }

    public static string BuildTextKey(string label)
    {
        var folded = new StringBuilder();
        foreach (var c in (Clean(label) ?? "").Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                folded.Append(c);
        return folded.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }
}
