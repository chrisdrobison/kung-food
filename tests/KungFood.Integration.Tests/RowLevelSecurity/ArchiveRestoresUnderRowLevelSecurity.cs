using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class ArchiveRestoresUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Started = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_restore_runs_queued_to_running_to_done_with_its_summary_and_its_upload_cleared()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var restores = scope.ServiceProvider.GetRequiredService<IArchiveRestoreRepository>();
        var restore = Queued(seeded.AccountA);
        var summary = new ArchiveRestoreSummary(
            2,
            1,
            1,
            [new ArchiveUnreadable("recipes/broken-0001.jsonld", "It is not JSON.")],
            ["Weeknights"],
            ["Holidays"]
        );

        await restores.AddAsync(seeded.HouseholdA, restore);
        var queued = await restores.FindAsync(seeded.HouseholdA, restore.Id);
        var running = await restores.MarkRunningAsync(seeded.HouseholdA, restore.Id);
        var progressed = await restores.RecordProgressAsync(seeded.HouseholdA, restore.Id, 3, 1);
        var midway = await restores.FindAsync(seeded.HouseholdA, restore.Id);
        var done = await restores.MarkDoneAsync(
            seeded.HouseholdA,
            restore.Id,
            summary,
            Started.AddSeconds(5)
        );
        var read = await restores.FindAsync(seeded.HouseholdA, restore.Id);
        var failedAfter = await restores.MarkFailedAsync(
            seeded.HouseholdA,
            restore.Id,
            ArchiveProblem.Unexpected,
            Started.AddSeconds(6)
        );

        await Assert.That(queued!.Status).IsEqualTo(ArchiveRestoreStatus.Queued);
        await Assert.That(queued.Blob).IsEqualTo(restore.Blob);
        await Assert.That(queued.FileName).IsEqualTo("kung-food.zip");
        await Assert.That(running).IsTrue();
        await Assert.That(progressed).IsTrue();
        await Assert.That(midway!.RecipesTotal).IsEqualTo(3);
        await Assert.That(midway.RecipesDone).IsEqualTo(1);
        await Assert.That(done).IsTrue();
        await Assert.That(read!.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(read.Blob).IsNull();
        await Assert.That(read.FinishedAt).IsNotNull();
        await Assert.That(read.Summary!.Added).IsEqualTo(2);
        await Assert.That(read.Summary.AlreadyHere).IsEqualTo(1);
        await Assert.That(read.Summary.PhotosAdded).IsEqualTo(1);
        await Assert
            .That(read.Summary.Unreadable)
            .IsEquivalentTo(summary.Unreadable, CollectionOrdering.Matching);
        await Assert
            .That(read.Summary.CookbooksMade)
            .IsEquivalentTo(["Weeknights"], CollectionOrdering.Matching);
        await Assert
            .That(read.Summary.CookbooksFilled)
            .IsEquivalentTo(["Holidays"], CollectionOrdering.Matching);
        await Assert.That(failedAfter).IsFalse();
    }

    [Test]
    public async Task A_failed_restore_keeps_its_reason_clears_its_upload_and_is_listed_newest_first()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var restores = scope.ServiceProvider.GetRequiredService<IArchiveRestoreRepository>();
        var older = Queued(seeded.AccountA);
        var newer = Queued(seeded.AccountA) with { StartedAt = Started.AddMinutes(5) };
        await restores.AddAsync(seeded.HouseholdA, older);
        await restores.AddAsync(seeded.HouseholdA, newer);

        var failed = await restores.MarkFailedAsync(
            seeded.HouseholdA,
            older.Id,
            ArchiveProblem.TooCompressed,
            Started.AddSeconds(5)
        );

        var read = await restores.FindAsync(seeded.HouseholdA, older.Id);
        var listed = await restores.ListAsync(seeded.HouseholdA, 10);
        var capped = await restores.ListAsync(seeded.HouseholdA, 1);
        await Assert.That(failed).IsTrue();
        await Assert.That(read!.Status).IsEqualTo(ArchiveRestoreStatus.Failed);
        await Assert.That(read.Failure).IsEqualTo(ArchiveProblem.TooCompressed);
        await Assert.That(read.Blob).IsNull();
        await Assert.That(listed.Select(r => r.Id).SequenceEqual([newer.Id, older.Id])).IsTrue();
        await Assert.That(capped.Select(r => r.Id)).IsEquivalentTo([newer.Id]);
    }

    [Test]
    public async Task Another_households_restore_is_neither_read_nor_changed_and_a_filterless_query_sees_none()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var restores = scope.ServiceProvider.GetRequiredService<IArchiveRestoreRepository>();
        var restore = Queued(seeded.AccountB);
        await restores.AddAsync(seeded.HouseholdB, restore);

        var readByA = await restores.FindAsync(seeded.HouseholdA, restore.Id);
        var runByA = await restores.MarkRunningAsync(seeded.HouseholdA, restore.Id);
        var failedByA = await restores.MarkFailedAsync(
            seeded.HouseholdA,
            restore.Id,
            ArchiveProblem.Unexpected,
            Started
        );
        var listedByA = await restores.ListAsync(seeded.HouseholdA, 10);
        var readByB = await restores.FindAsync(seeded.HouseholdB, restore.Id);

        await Assert.That(readByA).IsNull();
        await Assert.That(runByA).IsFalse();
        await Assert.That(failedByA).IsFalse();
        await Assert.That(listedByA).IsEmpty();
        await Assert.That(readByB!.Status).IsEqualTo(ArchiveRestoreStatus.Queued);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    app,
                    "SELECT count(*) FROM \"ArchiveRestores\" WHERE \"Id\" = @id",
                    ("id", restore.Id)
                )
            )
            .IsEqualTo(0L);
    }

    [Test]
    public async Task A_write_into_another_household_is_refused_by_the_database()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var app = await Databases.Open(System, Databases.AppResource);

        await Assert
            .That(async () =>
                await Databases.Run(
                    app,
                    "INSERT INTO \"ArchiveRestores\" (\"HouseholdId\", \"Id\", \"StartedBy\", \"StartedAt\", \"Size\", \"Status\", \"RecipesTotal\", \"RecipesDone\") VALUES (@household, @id, @account, now(), 1, 'Queued', 0, 0)",
                    ("household", seeded.HouseholdA),
                    ("id", Guid.NewGuid()),
                    ("account", seeded.AccountA)
                )
            )
            .Throws<Npgsql.PostgresException>();
    }

    private static ArchiveRestore Queued(Guid startedBy) =>
        new(
            Guid.NewGuid(),
            startedBy,
            Started,
            "kung-food.zip",
            1234,
            ArchiveRestoreStatus.Queued,
            new BlobId(Guid.NewGuid())
        );
}
