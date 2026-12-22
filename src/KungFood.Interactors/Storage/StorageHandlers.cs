using KungFood.Application.Storage;
using KungFood.Domain.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.Storage;

[WolverineHandler]
public static class StorageHandlers
{
    private const int LoggedFindings = 20;

    /// <summary>Raises the time limit of the storage check, since listing a large bucket is slow.</summary>
    public static void Configure(HandlerChain chain)
    {
        if (
            chain.MessageType == typeof(BackfillStoredBlobs)
            || chain.MessageType == typeof(ReconcileStoredBlobs)
            || chain.MessageType == typeof(SendDueStorageChecks)
        )
            chain.ExecutionTimeoutInSeconds = (int)TimeSpan.FromHours(1).TotalSeconds;
    }

    public static async Task<StorageUsedSummary> Handle(
        GetStorageUsed query,
        IStoredBlobRepository ledger,
        StorageQuotas quotas,
        CancellationToken cancellationToken
    ) =>
        new(
            await ledger.SumBytesAsync(query.Caller.HouseholdId, cancellationToken),
            (
                await quotas.GetHouseholdQuotaAsync(query.Caller.HouseholdId, cancellationToken)
            ).LimitBytes
        );

    public static async Task<StorageCheckReport> Handle(
        BackfillStoredBlobs command,
        IBlobInventory inventory,
        IStoredBlobRepository ledger,
        IStorageCheckRepository checks,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var began = clock.GetUtcNow();
        var listed = await inventory.ListAsync(cancellationToken);
        var added = await ledger.AddMissingAsync(
            [
                .. listed.Select(o => new StoredBlob(
                    o.HouseholdId,
                    o.Blob,
                    o.Bytes,
                    BlobKind.Unknown,
                    o.LastModified
                )),
            ],
            cancellationToken
        );

        var check = new StorageCheck(
            StorageCheckKind.Backfill,
            began,
            listed.Count,
            added,
            0,
            0,
            0,
            0
        );
        await checks.AddAsync(check, cancellationToken);
        return new StorageCheckReport(check, []);
    }

    public static async Task<StorageCheckReport> Handle(
        ReconcileStoredBlobs command,
        IBlobInventory inventory,
        IStoredBlobRepository ledger,
        IStorageCheckRepository checks,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var began = clock.GetUtcNow();
        var listed = await inventory.ListAsync(cancellationToken);
        var rows = await ledger.ListStoredBeforeAsync(began, cancellationToken);

        var recorded = rows.Select(r => (r.HouseholdId, r.Blob)).ToHashSet();
        var present = listed.Select(o => (o.HouseholdId, o.Blob)).ToHashSet();

        List<StorageFinding> findings = [];
        foreach (var blob in listed.Where(o => !recorded.Contains((o.HouseholdId, o.Blob))))
        {
            // Stored while the check ran: the row is there now, or the blob is gone again.
            if (await ledger.FindAsync(blob.HouseholdId, blob.Blob, cancellationToken) is not null)
                continue;
            if (
                await inventory.SizeOfAsync(blob.HouseholdId, blob.Blob, cancellationToken)
                is not { } size
            )
                continue;
            findings.Add(
                new StorageFinding(blob.HouseholdId, blob.Blob, StorageFindingKind.Unrecorded, size)
            );
        }

        foreach (var row in rows.Where(r => !present.Contains((r.HouseholdId, r.Blob))))
        {
            // Removed while the check ran, or stored since the listing: the object is there, or the row is gone.
            if (await ledger.FindAsync(row.HouseholdId, row.Blob, cancellationToken) is null)
                continue;
            if (
                await inventory.SizeOfAsync(row.HouseholdId, row.Blob, cancellationToken)
                is not null
            )
                continue;
            findings.Add(
                new StorageFinding(row.HouseholdId, row.Blob, StorageFindingKind.Missing, row.Bytes)
            );
        }

        var unrecorded = findings.Where(f => f.Kind == StorageFindingKind.Unrecorded).ToList();
        var missing = findings.Where(f => f.Kind == StorageFindingKind.Missing).ToList();
        var check = new StorageCheck(
            StorageCheckKind.Reconcile,
            began,
            listed.Count,
            0,
            unrecorded.Count,
            unrecorded.Sum(f => f.Bytes),
            missing.Count,
            missing.Sum(f => f.Bytes)
        );
        await checks.AddAsync(check, cancellationToken);

        var log = logs.CreateLogger("KungFood.Storage");
        if (findings.Count == 0)
            log.LogInformation(
                "The storage check found the bucket and the ledger agree: {Objects} objects.",
                listed.Count
            );
        else
            log.LogWarning(
                "The storage check found {Unrecorded} unrecorded objects ({UnrecordedBytes} bytes) and {Missing} missing ones ({MissingBytes} bytes). The first {Shown}: {Findings}",
                unrecorded.Count,
                check.UnrecordedBytes,
                missing.Count,
                check.MissingBytes,
                Math.Min(findings.Count, LoggedFindings),
                findings
                    .Take(LoggedFindings)
                    .Select(f => $"{f.HouseholdId:N}/{f.Blob.Value:N} {f.Kind}")
            );

        return new StorageCheckReport(check, findings);
    }

    public static async Task Handle(
        SendDueStorageChecks command,
        IStorageCheckRepository checks,
        TimeProvider clock,
        IMessageBus bus,
        CancellationToken cancellationToken
    )
    {
        var due = StorageCheckSchedule.ListDueChecks(
            clock.GetUtcNow(),
            await checks.FindLastRunTimeAsync(StorageCheckKind.Backfill, cancellationToken),
            await checks.FindLastRunTimeAsync(StorageCheckKind.Reconcile, cancellationToken)
        );
        foreach (var kind in due)
            if (kind == StorageCheckKind.Backfill)
                await bus.InvokeAsync(new BackfillStoredBlobs(), cancellationToken);
            else
                await bus.InvokeAsync(new ReconcileStoredBlobs(), cancellationToken);
    }
}
