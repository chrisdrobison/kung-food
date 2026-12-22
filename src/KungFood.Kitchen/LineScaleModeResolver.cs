using System.Text.RegularExpressions;

namespace KungFood.Kitchen;

/// <summary>
/// Finds a line's scale mode from what its note says the line is for (greasing is fixed, garnish is to taste), else from its food. Fixed
/// wins when both match.
/// </summary>
public static partial class LineScaleModeResolver
{
    private const string Before = @"(?<![\p{L}\p{N}_])";
    private const string After = @"(?![\p{L}\p{N}_])";

    public static ScaleMode ResolveScaleMode(ScaleMode foodMode, string? note)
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
