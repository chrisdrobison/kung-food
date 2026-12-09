using System.Text;

namespace KungFood.Domain.Imports;

/// <summary>The visible text of a page as it is sent to a model, and the comparison that decides whether something a model quotes is on the page.</summary>
public static class ReadableText
{
    /// <summary>The most characters of a page's text that go to a model; the rest is cut at a line or word end.</summary>
    public const int MaxCharacters = 24_000;

    /// <summary>The text cut to <see cref="MaxCharacters"/> at a line end when one lies in the last half, else at a word end.</summary>
    public static string Cut(string text)
    {
        if (text.Length <= MaxCharacters)
            return text;

        var window = text[..MaxCharacters];
        var cut = window.LastIndexOf('\n');
        if (cut < MaxCharacters / 2)
            cut = window.LastIndexOf(' ');
        return cut > 0 ? window[..cut] : window;
    }

    /// <summary>The text with whitespace collapsed, case ignored and typographic quotes, dashes and the fraction slash made plain.</summary>
    public static string Normalise(string text)
    {
        var plain = new StringBuilder(text.Length);
        var space = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || c is '​' or '﻿' or '­')
            {
                space = plain.Length > 0;
                continue;
            }
            if (space)
            {
                plain.Append(' ');
                space = false;
            }
            plain.Append(
                c switch
                {
                    '‘' or '’' or '‚' or '‛' or '′' => '\'',
                    '“' or '”' or '„' or '‟' or '″' => '"',
                    '‐' or '‑' or '‒' or '–' or '—' or '―' or '−' => '-',
                    '⁄' => '/',
                    _ => char.ToLowerInvariant(c),
                }
            );
        }
        return plain.ToString();
    }

    /// <summary>True when the quoted text, normalised, is in the already normalised text.</summary>
    public static bool Contains(string normalisedText, string quoted) =>
        Normalise(quoted) is { Length: > 0 } needle
        && normalisedText.Contains(needle, StringComparison.Ordinal);

    /// <summary>The text on one line with whitespace collapsed, as a quoted part is kept.</summary>
    public static string Tidy(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
