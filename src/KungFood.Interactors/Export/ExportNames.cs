using System.Text;
using KungFood.Domain.Text;

namespace KungFood.Interactors.Export;

/// <summary>The names an export gives its files: a slug of the title and, in an archive, enough of the recipe's id to tell two recipes of one title apart.</summary>
internal sealed class ExportNames
{
    public const int SlugMax = 60;

    private readonly HashSet<string> _taken = new(StringComparer.Ordinal);

    /// <summary>Lower-case ASCII letters, digits and single hyphens from the title, accents folded; at most 60 characters; <c>recipe</c> when nothing is left.</summary>
    public static string MakeSlug(string? title)
    {
        var slug = new StringBuilder();
        var gap = false;
        foreach (var c in TextKey.BuildTextKey(title ?? ""))
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                if (gap && slug.Length > 0)
                    slug.Append('-');
                gap = false;
                slug.Append(c);
            }
            else
                gap = true;
        }

        var text = slug.Length > SlugMax ? slug.ToString(0, SlugMax).TrimEnd('-') : slug.ToString();
        return text.Length == 0 ? "recipe" : text;
    }

    /// <summary>
    /// <c>&lt;slug&gt;-&lt;first 8 hex digits of the id&gt;</c>. When another recipe already holds that name (a version 7 id starts with a timestamp, so two
    /// made within a minute can share their first 8 digits) the id part grows by two digits at a time until the name is free.
    /// </summary>
    public string ClaimFileName(Guid id, string title)
    {
        var slug = MakeSlug(title);
        var hex = id.ToString("N");
        for (var length = 8; ; length += 2)
        {
            var name = $"{slug}-{hex[..Math.Min(length, hex.Length)]}";
            if (_taken.Add(name) || length >= hex.Length)
                return name;
        }
    }
}
