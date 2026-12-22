namespace KungFood.Domain.Storage;

/// <summary>Which storage checks are due: a backfill once, and a reconcile when none ran in the last day.</summary>
public static class StorageCheckSchedule
{
    public static readonly TimeSpan ReconcileEvery = TimeSpan.FromHours(24);

    public static IReadOnlyList<StorageCheckKind> ListDueChecks(
        DateTimeOffset now,
        DateTimeOffset? lastBackfill,
        DateTimeOffset? lastReconcile
    )
    {
        List<StorageCheckKind> due = [];
        if (lastBackfill is null)
            due.Add(StorageCheckKind.Backfill);
        if (lastReconcile is not { } reconciled || now - reconciled >= ReconcileEvery)
            due.Add(StorageCheckKind.Reconcile);
        return due;
    }
}
