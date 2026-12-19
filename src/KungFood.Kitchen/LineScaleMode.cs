using System.Text.RegularExpressions;

namespace KungFood.Kitchen;

/// <summary>
/// A line's scale mode: its note says what the line is for (butter for greasing is fixed, parsley for garnish is to taste),
/// over its food's mode. The note is read in lower case with phrases as whole words; "more" or "extra" in it means the
/// written amount belongs to the recipe, and when both lists match, fixed wins.
/// </summary>
public static partial class LineScaleMode
{
    private const string Before = @"(?<![\p{L}\p{N}_])";
    private const string After = @"(?![\p{L}\p{N}_])";

    public static ScaleMode For(ScaleMode foodMode, string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return foodMode;
        }
        var text = note.ToLowerInvariant();
        if (More().IsMatch(text))
        {
            return foodMode;
        }
        if (FixedPhrases().IsMatch(text))
        {
            return ScaleMode.Fixed;
        }
        return ToTastePhrases().IsMatch(text) ? ScaleMode.ToTaste : foodMode;
    }

    [GeneratedRegex(Before + "(more|extra)" + After)]
    private static partial Regex More();

    [GeneratedRegex(
        Before
            + "(for greasing|to grease|for the pan|for the tin|for the dish|for frying|for deep frying|for deep-frying|for shallow frying|for shallow-frying|for dusting|for the work surface|for rolling out)"
            + After
    )]
    private static partial Regex FixedPhrases();

    [GeneratedRegex(
        Before
            + "(for serving|to serve|for garnish|to garnish|for garnishing|for sprinkling|for finishing|to finish)"
            + After
    )]
    private static partial Regex ToTastePhrases();
}
