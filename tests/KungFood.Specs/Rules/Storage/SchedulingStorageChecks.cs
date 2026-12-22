using KungFood.Domain.Storage;

namespace KungFood.Specs.Rules.Storage;

public class SchedulingStorageChecks
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task A_backfill_is_due_when_there_has_never_been_one()
    {
        var due = StorageCheckSchedule.ListDueChecks(
            Now,
            lastBackfill: null,
            lastReconcile: Now.AddHours(-3)
        );

        await Assert.That(due).IsEquivalentTo([StorageCheckKind.Backfill]);
    }

    [Test]
    public async Task Nothing_is_due_when_a_reconcile_ran_three_hours_ago()
    {
        var due = StorageCheckSchedule.ListDueChecks(
            Now,
            lastBackfill: Now.AddDays(-9),
            lastReconcile: Now.AddHours(-3)
        );

        await Assert.That(due).IsEmpty();
    }

    [Test]
    public async Task A_reconcile_is_due_when_the_last_was_25_hours_ago()
    {
        var due = StorageCheckSchedule.ListDueChecks(
            Now,
            lastBackfill: Now.AddDays(-9),
            lastReconcile: Now.AddHours(-25)
        );

        await Assert.That(due).IsEquivalentTo([StorageCheckKind.Reconcile]);
    }

    [Test]
    public async Task A_reconcile_is_due_when_there_has_never_been_one()
    {
        var due = StorageCheckSchedule.ListDueChecks(
            Now,
            lastBackfill: Now.AddDays(-1),
            lastReconcile: null
        );

        await Assert.That(due).IsEquivalentTo([StorageCheckKind.Reconcile]);
    }

    [Test]
    public async Task On_a_first_start_the_backfill_comes_before_the_reconcile()
    {
        var due = StorageCheckSchedule.ListDueChecks(Now, lastBackfill: null, lastReconcile: null);

        await Assert
            .That(due.SequenceEqual([StorageCheckKind.Backfill, StorageCheckKind.Reconcile]))
            .IsTrue();
    }

    [Test]
    public async Task A_reconcile_exactly_24_hours_ago_is_due_again()
    {
        var due = StorageCheckSchedule.ListDueChecks(
            Now,
            lastBackfill: Now.AddDays(-9),
            lastReconcile: Now.AddHours(-24)
        );

        await Assert.That(due).IsEquivalentTo([StorageCheckKind.Reconcile]);
    }
}
