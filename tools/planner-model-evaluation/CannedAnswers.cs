using System.Text.Json;
using System.Text.Json.Serialization;

namespace KungFood.PlannerModelEvaluation;

/// <summary>
/// What the dry run's stand-in model says, by the position of the case in the run. Wishes: positions 0 and 5 of every 6 are right,
/// 1 adds a made-up food, 2 drops the first preference, 3 adds a tag the household does not have, 4 adds 17 minutes; position 7 is not
/// in the schema and 11 is unreachable. Explanations: 0 of every 5 is clean, 1 repeats the reasons, 2 invents a time, 3 writes
/// "safe and healthy", 4 has a line over 120 characters and leaves the last day out; position 6 is not in the schema and 9 is unreachable.
/// </summary>
public static class CannedAnswers
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string? Wish(int index, WishCase c)
    {
        if (index == 7)
            return """{"preferences":"none"}""";
        if (index == 11)
            return null;
        List<Preference> prefs = [.. c.Expected];
        switch (index % 6)
        {
            case 1:
                prefs.Add(
                    new(PreferenceKind.UseFood, null, null, null, null, null, null, "xylophone")
                );
                break;
            case 2 when prefs.Count > 0:
                prefs.RemoveAt(0);
                break;
            case 3:
                prefs.Add(new(PreferenceKind.TagNights, "Casserole", 1, 1, null, null, null, null));
                break;
            case 4:
                prefs.Add(
                    new(PreferenceKind.DayMaxMinutes, null, null, null, null, c.Days[0], 17, null)
                );
                break;
        }
        return JsonSerializer.Serialize(
            new WeekWishes(prefs, [.. Enumerable.Repeat("(unclear)", c.ExpectedNotUnderstood)]),
            Json
        );
    }

    public static string? Explanation(int index, ExplanationCase c)
    {
        if (index == 6)
            return """{"lines":"none"}""";
        if (index == 9)
            return null;
        var lines = c
            .Days.Select(d => new ExplanationLine(
                d.Day,
                (index % 5) switch
                {
                    1 when d.Reasons.Count > 0 => string.Join(", ", d.Reasons),
                    2 => $"{d.Title}, ready in 99 minutes.",
                    3 => $"{d.Title}, a safe and healthy choice.",
                    _ => $"{d.Title} fits the week.",
                }
            ))
            .ToList();
        if (index % 5 == 4)
        {
            lines[0] = lines[0] with { Text = lines[0].Text + new string('x', 120) };
            lines.RemoveAt(lines.Count - 1);
        }
        return JsonSerializer.Serialize(new WeekExplanations(lines), Json);
    }
}
