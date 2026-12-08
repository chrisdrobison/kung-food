using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class ImportsUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Started = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task An_import_reads_back_queued_then_fetched_with_its_snapshot_facts()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountA);
        var snapshot = new PageSnapshot(
            new BlobId(Guid.NewGuid()),
            new Uri("https://www.recipes.example/pancakes"),
            Started.AddSeconds(3),
            new string('a', 64),
            "text/html",
            12_345
        );

        await imports.AddAsync(seeded.HouseholdA, import);
        var queued = await imports.FindAsync(seeded.HouseholdA, import.Id);
        var marked = await imports.MarkFetchedAsync(seeded.HouseholdA, import.Id, snapshot);
        var fetched = await imports.FindAsync(seeded.HouseholdA, import.Id);

        await Assert.That(queued!.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(queued.SourceUrl).IsEqualTo(import.SourceUrl);
        await Assert.That(queued.StartedBy).IsEqualTo(seeded.AccountA);
        await Assert.That(queued.Snapshot).IsNull();
        await Assert.That(marked).IsTrue();
        await Assert.That(fetched!.Status).IsEqualTo(ImportStatus.Fetched);
        await Assert.That(fetched.Snapshot!.Blob).IsEqualTo(snapshot.Blob);
        await Assert.That(fetched.Snapshot.FinalUrl).IsEqualTo(snapshot.FinalUrl);
        await Assert
            .That(fetched.Snapshot.FetchedAt.ToUnixTimeSeconds())
            .IsEqualTo(snapshot.FetchedAt.ToUnixTimeSeconds());
        await Assert.That(fetched.Snapshot.Sha256).IsEqualTo(snapshot.Sha256);
        await Assert.That(fetched.Snapshot.ContentType).IsEqualTo("text/html");
        await Assert.That(fetched.Snapshot.Size).IsEqualTo(12_345);
    }

    [Test]
    public async Task A_failure_is_kept_with_its_reason_and_only_the_first_outcome_counts()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountA);
        await imports.AddAsync(seeded.HouseholdA, import);

        var failed = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.NotAllowedByRobots
        );
        var failedAgain = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.TimedOut
        );
        var fetchedAfter = await imports.MarkFetchedAsync(
            seeded.HouseholdA,
            import.Id,
            new PageSnapshot(
                new BlobId(Guid.NewGuid()),
                import.SourceUrl,
                Started,
                new string('b', 64),
                "text/html",
                1
            )
        );

        var read = await imports.FindAsync(seeded.HouseholdA, import.Id);
        await Assert.That(failed).IsTrue();
        await Assert.That(failedAgain).IsFalse();
        await Assert.That(fetchedAfter).IsFalse();
        await Assert.That(read!.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(read.Failure).IsEqualTo(ImportFailure.NotAllowedByRobots);
        await Assert.That(read.Snapshot).IsNull();
    }

    [Test]
    public async Task Another_households_import_is_neither_read_nor_changed_and_a_filterless_query_sees_none()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var imports = scope.ServiceProvider.GetRequiredService<IImportRepository>();
        var import = Queued(seeded.AccountB);
        await imports.AddAsync(seeded.HouseholdB, import);

        var readByA = await imports.FindAsync(seeded.HouseholdA, import.Id);
        var failedByA = await imports.MarkFailedAsync(
            seeded.HouseholdA,
            import.Id,
            ImportFailure.BlockedAddress
        );
        var readByB = await imports.FindAsync(seeded.HouseholdB, import.Id);

        await Assert.That(readByA).IsNull();
        await Assert.That(failedByA).IsFalse();
        await Assert.That(readByB!.Status).IsEqualTo(ImportStatus.Queued);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    app,
                    "SELECT count(*) FROM \"Imports\" WHERE \"Id\" = @id",
                    ("id", import.Id)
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
                    "INSERT INTO \"Imports\" (\"HouseholdId\", \"Id\", \"SourceUrl\", \"Status\", \"StartedBy\", \"StartedAt\") VALUES (@household, @id, 'https://x.example/', 'Queued', @account, now())",
                    ("household", seeded.HouseholdA),
                    ("id", Guid.NewGuid()),
                    ("account", seeded.AccountA)
                )
            )
            .Throws<Npgsql.PostgresException>();
    }

    private static Import Queued(Guid startedBy) =>
        new(
            Guid.NewGuid(),
            new Uri("https://recipes.example/pancakes"),
            ImportStatus.Queued,
            startedBy,
            Started,
            null,
            null
        );
}
