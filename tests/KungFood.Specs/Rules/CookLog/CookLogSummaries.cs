using KungFood.Domain.CookLog;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.CookLog;

public class CookLogSummaries
{
    private static readonly DateOnly Today = new(2026, 12, 7);
    private static readonly DateTimeOffset Recorded = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Recipe = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();

    private static CookLogEntry CreateCookedEntry(
        DateOnly on,
        TimeSpan? recordedLater = null,
        params EaterVerdict[] verdicts
    ) =>
        new(
            Guid.NewGuid(),
            Recipe,
            on,
            Rational.One,
            null,
            Sam,
            Recorded + (recordedLater ?? TimeSpan.Zero),
            verdicts
        );

    private static EaterVerdict CreateEaterVerdict(
        Guid eater,
        string name,
        Verdict verdict,
        string? note = null
    ) => new(eater, name, verdict, note);

    [Test]
    public async Task No_entries_have_no_summary()
    {
        await Assert.That(CookLogRules.Summarise([])).IsNull();
    }

    [Test]
    public async Task Two_entries_on_different_days_make_the_newer_the_last_cooked_the_count_two_and_the_latest_verdicts_by_name()
    {
        var older = CreateCookedEntry(
            Today.AddDays(-10),
            null,
            CreateEaterVerdict(Sam, "Sam", Verdict.Tolerated),
            CreateEaterVerdict(Robin, "Robin", Verdict.Loved)
        );
        var newer = CreateCookedEntry(
            Today.AddDays(-2),
            null,
            CreateEaterVerdict(Robin, "Robin", Verdict.Refused, "Changed his mind")
        );

        var summary = CookLogRules.Summarise([older, newer])!;

        await Assert.That(summary.LastCookedOn).IsEqualTo(Today.AddDays(-2));
        await Assert.That(summary.TimesCooked).IsEqualTo(2);
        await Assert
            .That(summary.Verdicts.Select(v => (v.EaterName, v.Verdict, v.CookedOn, v.Note)))
            .IsEquivalentTo(
                [
                    ("Robin", Verdict.Refused, Today.AddDays(-2), "Changed his mind"),
                    ("Sam", Verdict.Tolerated, Today.AddDays(-10), null),
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task The_latest_verdict_is_by_date_cooked_not_by_the_order_recorded()
    {
        var cookedLater = CreateCookedEntry(
            Today.AddDays(-1),
            null,
            CreateEaterVerdict(Sam, "Sam", Verdict.Loved)
        );
        var recordedLater = CreateCookedEntry(
            Today.AddDays(-30),
            TimeSpan.FromMinutes(5),
            CreateEaterVerdict(Sam, "Sam", Verdict.Refused)
        );

        var summary = CookLogRules.Summarise([recordedLater, cookedLater])!;

        await Assert.That(summary.LastCookedOn).IsEqualTo(Today.AddDays(-1));
        await Assert.That(summary.Verdicts.Single().Verdict).IsEqualTo(Verdict.Loved);
    }

    [Test]
    public async Task On_one_day_the_verdict_recorded_later_is_the_latest()
    {
        var first = CreateCookedEntry(Today, null, CreateEaterVerdict(Sam, "Sam", Verdict.Liked));
        var second = CreateCookedEntry(
            Today,
            TimeSpan.FromHours(2),
            CreateEaterVerdict(Sam, "Sam", Verdict.Refused)
        );

        var summary = CookLogRules.Summarise([second, first])!;

        await Assert.That(summary.Verdicts.Single().Verdict).IsEqualTo(Verdict.Refused);
    }

    [Test]
    public async Task An_eater_with_no_verdict_on_the_newest_entry_keeps_the_one_before()
    {
        var before = CreateCookedEntry(
            Today.AddDays(-5),
            null,
            CreateEaterVerdict(Robin, "Robin", Verdict.Liked)
        );
        var newest = CreateCookedEntry(Today);

        var summary = CookLogRules.Summarise([newest, before])!;

        await Assert.That(summary.TimesCooked).IsEqualTo(2);
        await Assert.That(summary.Verdicts.Single().Verdict).IsEqualTo(Verdict.Liked);
    }

    [Test]
    public async Task Entries_are_newest_first_by_date_cooked_then_by_when_recorded_then_by_id()
    {
        var oldest = CreateCookedEntry(Today.AddDays(-9));
        var sameDayEarlier = CreateCookedEntry(Today);
        var sameDayLater = CreateCookedEntry(Today, TimeSpan.FromMinutes(1));
        var middle = CreateCookedEntry(Today.AddDays(-3));
        var tied = new[]
        {
            CreateCookedEntry(Today.AddDays(-3)),
            CreateCookedEntry(Today.AddDays(-3)),
        }
            .OrderBy(e => e.Id)
            .ToArray();

        var listed = CookLogRules.SortNewestFirst([oldest, sameDayEarlier, middle, sameDayLater]);
        var ties = CookLogRules.SortNewestFirst([tied[0], tied[1]]);

        await Assert
            .That(listed.Select(e => e.Id))
            .IsEquivalentTo(
                [sameDayLater.Id, sameDayEarlier.Id, middle.Id, oldest.Id],
                CollectionOrdering.Matching
            );
        await Assert
            .That(ties.Select(e => e.Id))
            .IsEquivalentTo([tied[1].Id, tied[0].Id], CollectionOrdering.Matching);
    }
}
