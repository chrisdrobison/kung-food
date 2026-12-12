using System.Globalization;
using System.Text;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;

namespace KungFood.Domain.Calendar;

/// <summary>Writes a household's planned meals as an iCalendar (RFC 5545) feed of all-day events.</summary>
public static class CalendarFeedText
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
        Line(text, "BEGIN:VCALENDAR");
        Line(text, "VERSION:2.0");
        Line(text, "PRODID:-//Kung Food//Meal plan//EN");
        Line(text, "CALSCALE:GREGORIAN");
        Line(text, $"X-WR-CALNAME:{Escape(Name)}");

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
            Line(text, "BEGIN:VEVENT");
            Line(text, $"UID:{view.Meal.Id}@kungfood");
            Line(text, $"DTSTAMP:{stamped}");
            Line(text, $"DTSTART;VALUE=DATE:{DateOf(view.Meal.Day)}");
            Line(text, $"DTEND;VALUE=DATE:{DateOf(view.Meal.Day.AddDays(1))}");
            Line(text, $"SUMMARY:{Escape(Summary(view))}");
            Line(text, $"DESCRIPTION:{Description(view, roster)}");
            Line(text, "TRANSP:TRANSPARENT");
            Line(text, "END:VEVENT");
        }

        Line(text, "END:VCALENDAR");
        return text.ToString();
    }

    private static string Summary(PlannedMealView view) =>
        view.Meal.Kind switch
        {
            PlannedMealKind.EatingOut => "Eating out",
            PlannedMealKind.Leftovers => $"Leftovers: {view.Title ?? "a meal"}",
            _ => view.Title ?? "Recipe",
        };

    // Each part is escaped on its own, so the separators between them stay the escape for a newline.
    private static string Description(PlannedMealView view, IReadOnlyList<Eater> roster)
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

    private static string DateOf(DateOnly day) =>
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

    // A fold is a line end and a space, which counts in the 75 octets of the line it starts; a character is never cut.
    private static void Line(StringBuilder text, string line)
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
