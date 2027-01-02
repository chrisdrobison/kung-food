using System.Globalization;
using System.Text;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;

namespace KungFood.Domain.Calendar;

/// <summary>Writes a household's planned meals as an iCalendar (RFC 5545) feed of all-day events.</summary>
public static class CalendarFeedWriter
{
    private const int MaxOctets = 75;
    private const string NewLine = "\r\n";
    private const string Name = "Kung Food meal plan";

    /// <summary>
    /// The feed for <paramref name="meals"/>, by day and then place in the day. A meal marked not cooked is left out.
    /// <paramref name="stamp"/> is when it was written; an event's UID is its meal's id, so a calendar app keeps one event per meal.
    /// </summary>
    public static string Write(
        DateTimeOffset stamp,
        IReadOnlyList<PlannedMealView> meals,
        IReadOnlyList<Eater> roster
    )
    {
        var text = new StringBuilder();
        AppendFoldedLine(text, "BEGIN:VCALENDAR");
        AppendFoldedLine(text, "VERSION:2.0");
        AppendFoldedLine(text, "PRODID:-//Kung Food//Meal plan//EN");
        AppendFoldedLine(text, "CALSCALE:GREGORIAN");
        AppendFoldedLine(text, $"X-WR-CALNAME:{Escape(Name)}");

        var stamped = stamp.UtcDateTime.ToString(
            "yyyyMMdd'T'HHmmss'Z'",
            CultureInfo.InvariantCulture
        );
        foreach (
            var view in meals
                .Where(m => m.Outcome != PlannedOutcome.Skipped)
                .OrderBy(m => m.Meal.Day)
                .ThenBy(m => m.Meal.Position)
        )
        {
            AppendFoldedLine(text, "BEGIN:VEVENT");
            AppendFoldedLine(text, $"UID:{view.Meal.Id}@kungfood");
            AppendFoldedLine(text, $"DTSTAMP:{stamped}");
            AppendFoldedLine(text, $"DTSTART;VALUE=DATE:{FormatDate(view.Meal.Day)}");
            AppendFoldedLine(text, $"DTEND;VALUE=DATE:{FormatDate(view.Meal.Day.AddDays(1))}");
            AppendFoldedLine(text, $"SUMMARY:{Escape(BuildSummary(view))}");
            AppendFoldedLine(text, $"DESCRIPTION:{BuildDescription(view, roster)}");
            AppendFoldedLine(text, "TRANSP:TRANSPARENT");
            AppendFoldedLine(text, "END:VEVENT");
        }

        AppendFoldedLine(text, "END:VCALENDAR");
        return text.ToString();
    }

    private static string BuildSummary(PlannedMealView view) =>
        view.Meal.Kind switch
        {
            PlannedMealKind.EatingOut => "Eating out",
            PlannedMealKind.Leftovers => view.Title is { } source
                ? $"Leftovers: {source}"
                : "Leftovers",
            PlannedMealKind.Custom => view.Title ?? "Something else",
            _ => view.Title ?? "Recipe",
        };

    /// <summary>Builds an event's description, escaping each part on its own.</summary>
    private static string BuildDescription(PlannedMealView view, IReadOnlyList<Eater> roster)
    {
        var names = roster.Where(e => view.EaterIds.Contains(e.Id)).Select(e => e.Name).ToList();
        var parts = new List<string>
        {
            Escape($"Eating: {(names.Count > 0 ? string.Join(", ", names) : "nobody listed")}"),
        };
        if (view.Meal.Scale != Kitchen.Rational.One)
            parts.Add(Escape($"Scale: {view.Meal.Scale}"));
        if (view.RecipeGone)
            parts.Add(Escape("This recipe was deleted."));
        if (view.Meal.Note is { Length: > 0 } note)
            parts.Add(Escape($"Note: {note}"));
        return string.Join("\\n", parts);
    }

    private static string FormatDate(DateOnly day) =>
        day.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    private static string Escape(string value)
    {
        var escaped = new StringBuilder(value.Length);
        for (var at = 0; at < value.Length; at++)
        {
            switch (value[at])
            {
                case '\\':
                    escaped.Append("\\\\");
                    break;
                case ';':
                    escaped.Append("\\;");
                    break;
                case ',':
                    escaped.Append("\\,");
                    break;
                case '\r' when at + 1 < value.Length && value[at + 1] == '\n':
                    break;
                case '\r' or '\n':
                    escaped.Append("\\n");
                    break;
                case < ' ' and not '\t':
                case '\u007f':
                    break;
                default:
                    escaped.Append(value[at]);
                    break;
            }
        }
        return escaped.ToString();
    }

    /// <summary>Appends a line folded at 75 octets without splitting a character.</summary>
    private static void AppendFoldedLine(StringBuilder text, string line)
    {
        var used = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            var size = rune.Utf8SequenceLength;
            if (used + size > MaxOctets)
            {
                text.Append(NewLine).Append(' ');
                used = 1;
            }
            text.Append(rune.ToString());
            used += size;
        }
        text.Append(NewLine);
    }
}
