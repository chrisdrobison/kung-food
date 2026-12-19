using FluentResults;
using KungFood.Application.Storage;
using KungFood.Domain.Blobs;
using KungFood.Domain.Storage;
using KungFood.Integration.Tests.RecipePhotos;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using KungFood.Testing;
using Npgsql;

namespace KungFood.Integration.Tests.Storage;

public class StoringFiles
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static Blob Of(int bytes, string type = "image/jpeg") => new(new byte[bytes], type);

    private async Task<long> UsedAsync(Guid householdId) =>
        (
            await App.Send<StorageUsedSummary>(new GetStorageUsed(new(Guid.NewGuid(), householdId)))
        ).Bytes;

    [Test]
    public async Task A_household_that_stored_nothing_has_used_nothing()
    {
        var sam = await App.NewHouseholdAsync();

        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    public async Task Storage_used_is_the_exact_total_of_what_the_household_stored()
    {
        var sam = await App.NewHouseholdAsync();
        var alex = await App.NewHouseholdAsync();

        await App.Through<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(sam.HouseholdId, Of(1_000), BlobKind.Photo)
        );
        await App.Through<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(sam.HouseholdId, Of(20_000, "text/html"), BlobKind.Import)
        );
        await App.Through<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(sam.HouseholdId, Of(300_000, "application/zip"), BlobKind.Archive)
        );
        await App.Through<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(alex.HouseholdId, Of(7), BlobKind.Photo)
        );

        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(321_000);
        await Assert.That(await UsedAsync(alex.HouseholdId)).IsEqualTo(7);
    }

    [Test]
    public async Task A_photo_counts_with_its_variants_and_removing_it_frees_all_of_them()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var household = photos.Sam.HouseholdId;

        await photos.AddAsync(Pictures.Png(1921, 1081));
        var ready = await photos.SettledAsync();

        var sizes = await App.Through<IBlobStore, long[]>(async blobs =>
            [
                .. await Task.WhenAll(
                    ready.Blobs.Select(async id =>
                        (await blobs.ReadAsync(household, id))!.Content.LongLength
                    )
                ),
            ]
        );
        await Assert.That(sizes).Count().IsEqualTo(1 + 8);
        await Assert.That(await UsedAsync(household)).IsEqualTo(sizes.Sum());

        await photos.RemoveAsync();

        await Eventually.Must(
            async () => await UsedAsync(household) == 0,
            "the removed photo's bytes to be freed"
        );
    }

    [Test]
    public async Task Removing_a_blob_frees_its_bytes_even_when_the_object_was_already_gone()
    {
        var sam = await App.NewHouseholdAsync();
        var id = await App.Through<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(sam.HouseholdId, Of(500), BlobKind.Photo)
        );
        await App.Through<IBlobStore, bool>(blobs => blobs.RemoveAsync(sam.HouseholdId, id));

        var removed = await App.Through<HouseholdFiles, bool>(files =>
            files.RemoveAsync(sam.HouseholdId, id)
        );

        await Assert.That(removed).IsFalse();
        await Assert.That(await UsedAsync(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    public async Task When_the_ledger_cannot_be_written_the_blob_is_removed_and_the_failure_goes_on()
    {
        var nobody = Guid.NewGuid();

        await Assert
            .That(async () =>
                await App.Through<HouseholdFiles, BlobId>(files =>
                    files.StoreAsync(nobody, Of(64), BlobKind.Photo)
                )
            )
            .Throws<PostgresException>();

        await Assert.That(App.Blobs.StoresOf(nobody)).IsEqualTo(1);
        await Assert.That(App.Blobs.CountOf(nobody)).IsEqualTo(0);
    }
}
