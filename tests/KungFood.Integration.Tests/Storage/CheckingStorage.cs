using KungFood.Application.Storage;
using KungFood.Domain.Blobs;
using KungFood.Domain.Storage;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Storage;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Storage;

// The bucket and the ledger are shared by every test, so each test looks only at its own household.
// The checks read the whole bucket, so they do not run beside each other.
public class CheckingStorage
{
    private const string OneAtATime = "storage-checks";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static Blob Of(int bytes) => new(new byte[bytes], "image/jpeg");

    // Straight into the bucket, as a blob stored before the ledger existed.
    private Task<BlobId> PutBesideTheLedgerAsync(Guid household, int bytes) =>
        App.Through<IBlobStore, BlobId>(blobs => blobs.StoreAsync(household, Of(bytes)));

    private async Task<long> UsedAsync(Guid household) =>
        (
            await App.Send<StorageUsedSummary>(new GetStorageUsed(new(Guid.NewGuid(), household)))
        ).Bytes;

    [Test]
    [NotInParallel(OneAtATime)]
    public async Task The_backfill_counts_blobs_with_no_row_and_a_second_run_adds_nothing()
    {
        var sam = await App.NewHouseholdAsync();
        var ids = new[]
        {
            await PutBesideTheLedgerAsync(sam.HouseholdId, 100),
            await PutBesideTheLedgerAsync(sam.HouseholdId, 200),
            await PutBesideTheLedgerAsync(sam.HouseholdId, 300),
        };
        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(0);

        var first = await App.Send<StorageCheckReport>(new BackfillStoredBlobs());

        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(600);
        await Assert.That(first.Check.Kind).IsEqualTo(StorageCheckKind.Backfill);
        await Assert.That(first.Check.RowsAdded).IsGreaterThanOrEqualTo(3);
        await Assert.That(first.Check.ObjectsListed).IsGreaterThanOrEqualTo(3);
        var row = await App.Through<IStoredBlobRepository, StoredBlob?>(rows =>
            rows.FindAsync(sam.HouseholdId, ids[0])
        );
        await Assert.That(row!.Kind).IsEqualTo(BlobKind.Unknown);
        await Assert.That(row.Bytes).IsEqualTo(100);

        var second = await App.Send<StorageCheckReport>(new BackfillStoredBlobs());

        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(600);
        await Assert.That(second.Check.RowsAdded).IsLessThan(first.Check.RowsAdded);
    }

    [Test]
    [NotInParallel(OneAtATime)]
    public async Task The_backfill_leaves_the_kind_of_a_blob_that_has_a_row()
    {
        var sam = await App.NewHouseholdAsync();
        var id = await App.Through<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(sam.HouseholdId, Of(40), BlobKind.Import)
        );

        await App.Send<StorageCheckReport>(new BackfillStoredBlobs());

        var row = await App.Through<IStoredBlobRepository, StoredBlob?>(rows =>
            rows.FindAsync(sam.HouseholdId, id)
        );
        await Assert.That(row!.Kind).IsEqualTo(BlobKind.Import);
        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(40);
    }

    [Test]
    [NotInParallel(OneAtATime)]
    public async Task The_reconcile_reports_a_blob_with_no_row_as_unrecorded_and_deletes_nothing()
    {
        var sam = await App.NewHouseholdAsync();
        var id = await PutBesideTheLedgerAsync(sam.HouseholdId, 128);
        App.Clock.Advance(TimeSpan.FromMinutes(1));

        var report = await App.Send<StorageCheckReport>(new ReconcileStoredBlobs());

        await Assert
            .That(report.Findings.Where(f => f.HouseholdId == sam.HouseholdId))
            .IsEquivalentTo([
                new StorageFinding(sam.HouseholdId, id, StorageFindingKind.Unrecorded, 128),
            ]);
        await Assert.That(report.Check.Kind).IsEqualTo(StorageCheckKind.Reconcile);
        await Assert.That(report.Check.UnrecordedCount).IsGreaterThanOrEqualTo(1);
        await Assert.That(report.Check.UnrecordedBytes).IsGreaterThanOrEqualTo(128);
        await Assert
            .That(
                await App.Through<IBlobStore, Blob?>(blobs => blobs.ReadAsync(sam.HouseholdId, id))
            )
            .IsNotNull();
        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    [NotInParallel(OneAtATime)]
    public async Task The_reconcile_reports_a_row_with_no_blob_as_missing_and_changes_no_row()
    {
        var sam = await App.NewHouseholdAsync();
        var id = await App.Through<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(sam.HouseholdId, Of(256), BlobKind.Photo)
        );
        await App.Through<IBlobStore, bool>(blobs => blobs.RemoveAsync(sam.HouseholdId, id));
        App.Clock.Advance(TimeSpan.FromMinutes(1));

        var report = await App.Send<StorageCheckReport>(new ReconcileStoredBlobs());

        await Assert
            .That(report.Findings.Where(f => f.HouseholdId == sam.HouseholdId))
            .IsEquivalentTo([
                new StorageFinding(sam.HouseholdId, id, StorageFindingKind.Missing, 256),
            ]);
        await Assert.That(report.Check.MissingCount).IsGreaterThanOrEqualTo(1);
        await Assert.That(report.Check.MissingBytes).IsGreaterThanOrEqualTo(256);
        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(256);
    }

    [Test]
    [NotInParallel(OneAtATime)]
    public async Task The_reconcile_reports_nothing_for_a_household_whose_blobs_and_rows_agree()
    {
        var sam = await App.NewHouseholdAsync();
        await App.Through<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(sam.HouseholdId, Of(90), BlobKind.Photo)
        );
        App.Clock.Advance(TimeSpan.FromMinutes(1));

        var report = await App.Send<StorageCheckReport>(new ReconcileStoredBlobs());

        await Assert.That(report.Findings.Where(f => f.HouseholdId == sam.HouseholdId)).IsEmpty();
    }

    [Test]
    [NotInParallel(OneAtATime)]
    public async Task Each_check_is_kept_and_the_schedule_reads_when_it_last_ran()
    {
        App.Clock.Advance(TimeSpan.FromDays(400));
        var ran = App.Clock.GetUtcNow();

        await App.Send<StorageCheckReport>(new ReconcileStoredBlobs());

        var last = await App.Through<IStorageCheckRepository, DateTimeOffset?>(checks =>
            checks.LastRanAsync(StorageCheckKind.Reconcile)
        );
        await Assert.That(last!.Value).IsGreaterThanOrEqualTo(ran);
    }
}
