using System.Text.Json;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Text;
using KungFood.Kitchen;
using KungFood.Repositories;

namespace KungFood.Interactors.Archives;

/// <summary>
/// Adds the entries of one archived cook log file to a restored recipe. A verdict is kept only when the household has an eater whose name has the
/// same <see cref="TextKey"/>; an ambiguous name keeps none, and no eater is ever made.
/// </summary>
internal sealed class CookLogRestorer(
    Guid householdId,
    Guid recordedBy,
    DateTimeOffset now,
    IReadOnlyList<Eater> roster,
    ICookLogRepository cookLog
)
{
    private static readonly JsonDocumentOptions Strict = new() { MaxDepth = 16 };

    private readonly Dictionary<string, Eater?> _byName = roster
        .GroupBy(e => TextKey.BuildTextKey(e.Name))
        .ToDictionary(g => g.Key, g => g.Count() == 1 ? g.First() : null);

    /// <summary>Adds what can be read and says what could not: null when all was added.</summary>
    public async Task<string?> AddAsync(
        byte[] json,
        Guid recipeId,
        CancellationToken cancellationToken
    )
    {
        List<CookLogEntry> entries = [];
        var skipped = 0;
        try
        {
            using var document = JsonDocument.Parse(json, Strict);
            var root = document.RootElement;
            if (root.GetProperty("formatVersion").GetInt32() > 1)
                return "This cook log was made by a newer version of Kung Food.";
            foreach (var item in root.GetProperty("entries").EnumerateArray())
            {
                if (Read(item, recipeId) is { } entry)
                    entries.Add(entry);
                else
                    skipped++;
            }
        }
        catch (Exception bad)
            when (bad
                    is JsonException
                        or InvalidOperationException
                        or KeyNotFoundException
                        or FormatException
            )
        {
            return "This is not a cook log file that Kung Food made.";
        }

        foreach (var entry in entries)
            await cookLog.AddAsync(householdId, entry, cancellationToken);
        return skipped == 0 ? null : $"{skipped} cook log entries could not be read.";
    }

    private CookLogEntry? Read(JsonElement item, Guid recipeId)
    {
        if (
            !DateOnly.TryParseExact(
                item.GetProperty("cookedOn").GetString(),
                "yyyy-MM-dd",
                null,
                System.Globalization.DateTimeStyles.None,
                out var cookedOn
            )
            || CookLogRules.FindDateProblem(cookedOn, DateOnly.FromDateTime(now.UtcDateTime))
                is not null
        )
            return null;

        var scale = item.GetProperty("scale");
        if (
            CookLogRules.ParseScale(
                scale.GetProperty("numerator").GetInt64(),
                scale.GetProperty("denominator").GetInt64()
            )
            is not { } exact
        )
            return null;

        var note = CookLogRules.CleanNote(ReadOptionalString(item, "note"));
        if (note is { Length: > CookLogRules.NoteMaxLength })
            return null;

        List<EaterVerdict> verdicts = [];
        foreach (var given in item.GetProperty("verdicts").EnumerateArray())
        {
            if (
                !Enum.TryParse<Verdict>(given.GetProperty("verdict").GetString(), out var verdict)
                || !Enum.IsDefined(verdict)
            )
                return null;
            var verdictNote = CookLogRules.CleanNote(ReadOptionalString(given, "note"));
            if (verdictNote is { Length: > CookLogRules.VerdictNoteMaxLength })
                return null;

            if (
                _byName.GetValueOrDefault(
                    TextKey.BuildTextKey(given.GetProperty("eater").GetString() ?? "")
                )
                    is { } eater
                && verdicts.All(v => v.EaterId != eater.Id)
            )
                verdicts.Add(new EaterVerdict(eater.Id, eater.Name, verdict, verdictNote));
        }

        return new CookLogEntry(
            Guid.CreateVersion7(),
            recipeId,
            cookedOn,
            exact,
            note,
            recordedBy,
            now,
            verdicts
        );
    }

    private static string? ReadOptionalString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() : null;
}
