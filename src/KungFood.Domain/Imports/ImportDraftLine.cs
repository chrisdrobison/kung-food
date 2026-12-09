using KungFood.Kitchen;

namespace KungFood.Domain.Imports;

/// <summary>
/// One ingredient line of a draft. <paramref name="Text"/> is the page's line exactly as written; the quantity, food and
/// note are what the Kitchen parser found. A line it could not read keeps only its text and is marked unsure.
/// </summary>
/// <param name="Quantity">An exact amount or an exact range, with its unit; null when the line has none or is unsure.</param>
public sealed record ImportDraftLine(
    string Text,
    Quantity? Quantity,
    string? Food,
    string? Note,
    bool Unsure
)
{
    /// <summary>True when a model read this line and the checks passed; the member must confirm it. The line's text is still the page's.</summary>
    public bool SuggestedByAi { get; init; }

    /// <summary>True when the parser read this line but it still looks read wrongly (see <see cref="LineDoubt"/>). The line is not unsure and needs no confirmation.</summary>
    public bool Doubtful { get; init; }

    public static ImportDraftLine From(string text)
    {
        var parsed = IngredientLineParser.Parse(text);
        return parsed.IsParsed && Fits(parsed.Quantity)
            ? new(text, parsed.Quantity, parsed.Food, parsed.Note, false)
            {
                Doubtful = LineDoubt.Of(text, parsed.Quantity, parsed.Food),
            }
            : new(text, null, null, null, true);
    }

    // An amount beyond the recipe API's 64-bit fractions cannot be handed on, so the line counts as unread.
    internal static bool Fits(Quantity? quantity) =>
        quantity is null || (FitsLong(quantity.Lo) && (quantity.Hi is not { } hi || FitsLong(hi)));

    private static bool FitsLong(Rational amount) =>
        amount.Numerator <= long.MaxValue && amount.Denominator <= long.MaxValue;
}
