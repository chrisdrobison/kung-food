using System.Text.RegularExpressions;
using KungFood.Kitchen;

namespace KungFood.Domain.Imports;

/// <summary>
/// Turns a model's reading of lines the parser was unsure of or doubtful about into read lines, or leaves them alone. The model never gives a number
/// that is kept: each amount is text it must have copied from the line, and the Kitchen engine reads it. A line whose answer fails
/// any check, or whose index was answered twice or not asked, stays exactly as it was.
/// </summary>
public static partial class LineSuggestions
{
    public const int MaxLines = 60;
    public const int MaxLineLength = 400;

    private const string Glyphs = "½⅓⅔¼¾⅕⅖⅗⅘⅙⅚⅛⅜⅝⅞";

    [GeneratedRegex(
        $@"\d+[ -]\d+/\d+|\d+[ -]?[{Glyphs}]|\d+/\d+|[{Glyphs}]|\d+\.\d+|\.\d+|\d+",
        RegexOptions.CultureInvariant,
        2000
    )]
    private static partial Regex AmountToken();

    /// <summary>The unsure and doubtful lines of the draft, numbered by their place among all its lines, the first <see cref="MaxLines"/> of them.</summary>
    public static IReadOnlyList<AskedLine> Asked(ImportDraft draft) =>
        [
            .. draft
                .IngredientGroups.SelectMany(group => group.Lines)
                .Select((line, index) => (line, index))
                .Where(entry =>
                    entry.line is { Text.Length: > 0 and <= MaxLineLength }
                    && (entry.line.Unsure || entry.line.Doubtful)
                )
                .Take(MaxLines)
                .Select(entry =>
                {
                    var guess = IngredientLineParser.Parse(entry.line.Text);
                    return new AskedLine(
                        entry.index,
                        entry.line.Text,
                        guess.Food,
                        guess.Note,
                        guess.Quantity?.Unit?.Code
                    );
                }),
        ];

    /// <summary>The draft with every line the model read and the checks passed replaced by the read line; the model is named when any was.</summary>
    public static ImportDraft Apply(
        ImportDraft draft,
        IReadOnlyList<AskedLine> asked,
        IngredientLinesAnswer answer,
        string model
    )
    {
        var byIndex = (answer.Lines ?? [])
            .GroupBy(line => line.Index)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single());
        var sources = asked.ToDictionary(line => line.Index, line => line.Text);

        var next = 0;
        var changed = false;
        var groups = new List<ImportDraftIngredientGroup>();
        foreach (var group in draft.IngredientGroups)
        {
            var lines = new List<ImportDraftLine>();
            foreach (var line in group.Lines)
            {
                var index = next++;
                if (
                    sources.TryGetValue(index, out var source)
                    && source == line.Text
                    && (line.Unsure || line.Doubtful)
                    && byIndex.TryGetValue(index, out var suggested)
                    && Check(line.Text, suggested) is { } read
                    && !SameReading(line, read)
                )
                {
                    lines.Add(read);
                    changed = true;
                }
                else
                    lines.Add(line);
            }
            groups.Add(group with { Lines = lines });
        }

        return changed
            ? draft with
            {
                IngredientGroups = groups,
                AiModels = [.. draft.AiModels.Append(model).Distinct()],
            }
            : draft;
    }

    /// <summary>The read line for one answer, or null when any check fails: the food, the note, the unit and every amount must be in the line, the food must not hold an amount the answer gave, and the amounts and unit must be ones the Kitchen engine reads.</summary>
    public static ImportDraftLine? Check(string source, IngredientLineAnswer answer)
    {
        var line = ReadableText.Normalise(source);
        var food = ReadableText.Tidy(answer.Food ?? "");
        if (!food.Any(char.IsLetter) || !ReadableText.Contains(line, food))
            return null;

        var note = ReadableText.Tidy(answer.Note ?? "");
        if (note.Length > 0 && !ReadableText.Contains(line, note))
            return null;

        if (!TryQuantify(source, line, answer, out var quantity))
            return null;

        var amounts = new[] { answer.Amount, answer.AmountTo }
            .Select(amount => ReadableText.Normalise(amount ?? ""))
            .Where(amount => amount.Length > 0);
        var inFood = AmountToken().Matches(food).Select(match => match.Value).ToHashSet();
        if (amounts.Any(inFood.Contains))
            return null;

        return new ImportDraftLine(source, quantity, food, note.Length > 0 ? note : null, false)
        {
            SuggestedByAi = true,
        };
    }

    private static bool SameReading(ImportDraftLine parsed, ImportDraftLine read) =>
        !parsed.Unsure
        && parsed.Quantity == read.Quantity
        && parsed.Food == read.Food
        && parsed.Note == read.Note;

    private static bool TryQuantify(
        string source,
        string line,
        IngredientLineAnswer answer,
        out Quantity? quantity
    )
    {
        quantity = null;
        var amount = ReadableText.Normalise(answer.Amount ?? "");
        var amountTo = ReadableText.Normalise(answer.AmountTo ?? "");
        var unitName = ReadableText.Tidy(answer.Unit ?? "").TrimEnd('.');
        if (amount.Length == 0)
            return amountTo.Length == 0 && unitName.Length == 0;

        var tokens = AmountToken().Matches(line).Select(match => match.Value).ToHashSet();
        if (!tokens.Contains(amount) || IngredientLineParser.ParseAmount(amount) is not { } lo)
            return false;

        Rational? hi = null;
        if (amountTo.Length > 0)
        {
            if (
                !tokens.Contains(amountTo)
                || IngredientLineParser.ParseAmount(amountTo) is not { } to
                || to < lo
            )
                return false;
            hi = to;
        }

        Unit? unit = null;
        if (unitName.Length > 0)
        {
            unit = IngredientLineParser.FindUnit(unitName);
            if (unit is null || !AppearsAsAWord(source, unitName))
                return false;
        }

        quantity = hi is { } high ? Quantity.Range(lo, high, unit) : Quantity.Exact(lo, unit);
        return ImportDraftLine.Fits(quantity);
    }

    // One letter is a different unit in each case (T and t), so only longer names ignore case.
    private static bool AppearsAsAWord(string source, string name) =>
        Regex.IsMatch(
            source,
            $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}])",
            name.Length == 1
                ? RegexOptions.CultureInvariant
                : RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(2)
        );
}
