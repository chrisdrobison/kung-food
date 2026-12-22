using System.Text;
using KungFood.Domain.Calendar;
using static KungFood.Specs.Rules.Calendar.CalendarFeedScenes;

namespace KungFood.Specs.Rules.Calendar;

public class CalendarFeedLines
{
    [Test]
    public async Task Text_is_escaped_with_backslashes_semicolons_commas_and_newlines()
    {
        var meal = CreateRecipeMeal(
            "Mac; cheese, with \\ more",
            new DateOnly(2026, 12, 15),
            note: "one\r\ntwo\nthree\rfour"
        );

        var text = CalendarFeedWriter.Write(Stamp, [meal], Roster);

        await Assert.That(Unfold(text)).Contains("SUMMARY:Mac\\; cheese\\, with \\\\ more\r\n");
        await Assert.That(Unfold(text)).Contains("Note: one\\ntwo\\nthree\\nfour\r\n");
        await Assert.That(text.Replace("\r\n", "")).DoesNotContain("\n");
        await Assert.That(text.Replace("\r\n", "")).DoesNotContain("\r");
    }

    [Test]
    public async Task A_line_longer_than_75_octets_is_folded_with_CRLF_and_a_space_and_unfolds_to_the_original()
    {
        var title = string.Concat(Enumerable.Repeat("Slow-cooked chili with beans ", 8)).Trim();
        var meal = CreateRecipeMeal(title, new DateOnly(2026, 12, 15));

        var text = CalendarFeedWriter.Write(Stamp, [meal], Roster);

        await Assert
            .That(SplitPhysicalLines(text).Max(l => Encoding.UTF8.GetByteCount(l)))
            .IsLessThanOrEqualTo(75);
        await Assert.That(text).Contains("\r\n ");
        await Assert.That(SplitLines(text)).Contains($"SUMMARY:{title}");
    }

    [Test]
    [Arguments("é")]
    [Arguments("日")]
    [Arguments("🍲")]
    public async Task Folding_never_splits_a_multi_byte_character_wherever_the_fold_falls(
        string character
    )
    {
        for (var shift = 0; shift < 5; shift++)
        {
            var title =
                new string('a', 60 + shift) + string.Concat(Enumerable.Repeat(character, 30));
            var meal = CreateRecipeMeal(title, new DateOnly(2026, 12, 15));

            var text = CalendarFeedWriter.Write(Stamp, [meal], Roster);

            await Assert
                .That(SplitPhysicalLines(text).Max(l => Encoding.UTF8.GetByteCount(l)))
                .IsLessThanOrEqualTo(75);
            await Assert.That(SplitLines(text)).Contains($"SUMMARY:{title}");
            await Assert
                .That(Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text)))
                .IsEqualTo(text);
            foreach (var line in SplitPhysicalLines(text))
                await Assert
                    .That(char.IsLowSurrogate(line[^1]) && !char.IsHighSurrogate(line[^2]))
                    .IsFalse();
        }
    }
}
