using System.Globalization;

namespace KungFood.Domain.Recipes;

public static class RecipeSnippet
{
    public const int MaxLength = 120;

    /// <summary>
    /// The text on one line, cut to <see cref="MaxLength"/> characters around the first word of
    /// <paramref name="query"/> it holds, with an ellipsis where it was cut.
    /// </summary>
    public static string CutSnippet(string text, string query)
    {
        var flat = string.Join(
            ' ',
            text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        );
        if (flat.Length <= MaxLength)
            return flat;

        var start = Math.Max(0, FindFirstHit(flat, query) - 30);
        var lead = start > 0 ? "…" : "";
        var end = Math.Min(flat.Length, start + MaxLength - lead.Length);
        var trail = "";
        if (end < flat.Length)
        {
            end--;
            trail = "…";
        }
        return lead + flat[start..end].Trim() + trail;
    }

    private static int FindFirstHit(string text, string query) =>
        query
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.Trim('"', '-', '\''))
            .Where(w => w.Length >= 2)
            .Select(w =>
                CultureInfo.InvariantCulture.CompareInfo.IndexOf(
                    text,
                    w,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace
                )
            )
            .Where(i => i >= 0)
            .DefaultIfEmpty(0)
            .Min();
}
