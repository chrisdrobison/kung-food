using KungFood.Domain.CookbookActivity;

namespace KungFood.Specs.Rules.CookbookActivity;

/// <summary>How cookbook happenings become activity entries (issue 374 scenarios).</summary>
public class CookbookActivityEntries
{
    private static readonly Guid Pie = Guid.NewGuid();
    private static readonly Guid Soup = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Ben = Guid.NewGuid();
    private static readonly Guid Smiths = Guid.NewGuid();
    private static readonly Guid Joneses = Guid.NewGuid();

    private static DateTimeOffset At(int minute) =>
        new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero).AddMinutes(minute);

    private static CookbookHappening Happened(
        CookbookActivityKind kind,
        int minute,
        Guid? recipe = null,
        Guid? who = null,
        Guid? household = null,
        string? comment = null
    ) => new(kind, recipe ?? Pie, "Leek pie", who ?? Ana, household ?? Smiths, At(minute), comment);

    [Test]
    public async Task The_newest_entry_comes_first_and_the_order_does_not_depend_on_the_order_given()
    {
        var added = Happened(CookbookActivityKind.Added, 1);
        var changed = Happened(CookbookActivityKind.Changed, 3);
        var commented = Happened(CookbookActivityKind.Commented, 2, comment: "Lovely");

        var forward = CookbookActivityRules.GroupIntoEntries([added, commented, changed]);
        var backward = CookbookActivityRules.GroupIntoEntries([changed, commented, added]);

        await Assert.That(forward.SequenceEqual([changed, commented, added])).IsTrue();
        await Assert.That(backward.SequenceEqual(forward)).IsTrue();
    }

    [Test]
    public async Task Seven_Saves_by_one_person_with_nothing_between_are_one_entry_at_the_last_time()
    {
        var entries = CookbookActivityRules.GroupIntoEntries([
            Happened(CookbookActivityKind.Changed, 1),
            Happened(CookbookActivityKind.Changed, 2),
            Happened(CookbookActivityKind.Changed, 3),
        ]);

        await Assert.That(entries.Count).IsEqualTo(1);
        await Assert.That(entries[0].At).IsEqualTo(At(3));
    }

    [Test]
    public async Task Seven_A_comment_between_two_saves_keeps_them_apart()
    {
        var entries = CookbookActivityRules.GroupIntoEntries([
            Happened(CookbookActivityKind.Changed, 1),
            Happened(CookbookActivityKind.Commented, 2, comment: "Nice"),
            Happened(CookbookActivityKind.Changed, 3),
        ]);

        await Assert
            .That(entries.Select(e => e.Kind))
            .IsEquivalentTo([
                CookbookActivityKind.Changed,
                CookbookActivityKind.Commented,
                CookbookActivityKind.Changed,
            ]);
    }

    [Test]
    public async Task Saves_by_another_person_another_household_or_another_recipe_are_not_joined()
    {
        var entries = CookbookActivityRules.GroupIntoEntries([
            Happened(CookbookActivityKind.Changed, 1),
            Happened(CookbookActivityKind.Changed, 2, who: Ben),
            Happened(CookbookActivityKind.Changed, 3, household: Joneses),
            Happened(CookbookActivityKind.Changed, 4, recipe: Soup),
        ]);

        await Assert.That(entries.Count).IsEqualTo(4);
    }

    [Test]
    public async Task Only_saves_are_joined_so_two_comments_in_a_row_stay_two_entries()
    {
        var entries = CookbookActivityRules.GroupIntoEntries([
            Happened(CookbookActivityKind.Commented, 1, comment: "One"),
            Happened(CookbookActivityKind.Commented, 2, comment: "Two"),
        ]);

        await Assert.That(entries.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Eleven_Only_the_newest_fifty_entries_are_kept()
    {
        var many = Enumerable
            .Range(0, 60)
            .Select(i => Happened(CookbookActivityKind.Commented, i, comment: $"No. {i}"));

        var entries = CookbookActivityRules.GroupIntoEntries(many);

        await Assert.That(entries.Count).IsEqualTo(CookbookActivityRules.MaxEntries);
        await Assert.That(entries[0].At).IsEqualTo(At(59));
        await Assert.That(entries[^1].At).IsEqualTo(At(10));
    }

    [Test]
    public async Task Saves_are_joined_before_the_limit_is_applied()
    {
        var saves = Enumerable.Range(0, 60).Select(i => Happened(CookbookActivityKind.Changed, i));

        await Assert.That(CookbookActivityRules.GroupIntoEntries(saves).Count).IsEqualTo(1);
    }

    [Test]
    public async Task Entries_with_the_same_time_come_in_a_fixed_order()
    {
        var one = Happened(CookbookActivityKind.Commented, 1, who: Ana, comment: "A");
        var two = Happened(CookbookActivityKind.Commented, 1, who: Ben, comment: "B");

        var first = CookbookActivityRules.GroupIntoEntries([one, two]);
        var second = CookbookActivityRules.GroupIntoEntries([two, one]);

        await Assert.That(first.SequenceEqual(second)).IsTrue();
    }
}
