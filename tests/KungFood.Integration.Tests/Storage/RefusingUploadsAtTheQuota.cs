using System.Text;
using FluentResults;
using KungFood.Application.Admin;
using KungFood.Application.Archives;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Domain.Storage;
using KungFood.Integration.Tests.Archives;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.Imports;
using KungFood.Integration.Tests.RecipePhotos;
using KungFood.Integration.Tests.UseCases;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Storage;

/// <summary>Uploads refused when a household is at its storage quota.</summary>
public class RefusingUploadsAtTheQuota
{
    private const int Mb = 1_048_576;

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<Caller> CreateHouseholdWithQuotaAsync(int mb, int storedBytes)
    {
        var sam = await App.CreateHouseholdAsync();
        await App.Send<Result>(new SetHouseholdStorageQuota(Guid.NewGuid(), sam.HouseholdId, mb));
        await App.UsePortAsync<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(
                sam.HouseholdId,
                new Blob(new byte[storedBytes], "application/octet-stream"),
                BlobKind.Photo
            )
        );
        return sam;
    }

    private async Task<long> GetUsedBytesAsync(Caller who) =>
        (await App.Send<StorageUsedSummary>(new GetStorageUsed(who))).Bytes;

    private static byte[] Zip() =>
        ArchiveFiles.Zip(
            ("manifest.json", ArchiveFiles.Manifest),
            (
                "recipes/toast-1.jsonld",
                ArchiveFiles.EncodeUtf8(ExportFixtures.ReadExpectedFile("handwritten-toast.jsonld"))
            )
        );

    [Test]
    public async Task At_the_quota_a_recipe_photo_is_refused_and_nothing_is_stored()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var sam = photos.Sam;
        await App.Send<Result>(new SetHouseholdStorageQuota(Guid.NewGuid(), sam.HouseholdId, 1));
        await App.UsePortAsync<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(
                sam.HouseholdId,
                new Blob(new byte[Mb], "application/octet-stream"),
                BlobKind.Photo
            )
        );

        var added = await photos.AddAsync(GeneratedPictures.CreatePng(64, 64));

        await Assert.That(added.Errors.Single()).IsTypeOf<StorageQuotaReached>();
        await Assert.That(photos.Blobs).IsEqualTo(1);
        await Assert.That(await GetUsedBytesAsync(sam)).IsEqualTo(Mb);
        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
    }

    [Test]
    public async Task Below_the_quota_a_photo_larger_than_what_is_left_is_still_stored()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await App.Send<Result>(
            new SetHouseholdStorageQuota(Guid.NewGuid(), photos.Sam.HouseholdId, 1)
        );
        await App.UsePortAsync<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(
                photos.Sam.HouseholdId,
                new Blob(new byte[Mb - 10], "application/octet-stream"),
                BlobKind.Photo
            )
        );

        var added = await photos.AddAsync(GeneratedPictures.CreatePng(64, 64));

        await Assert.That(added.IsSuccess).IsTrue();
    }

    [Test]
    public async Task An_admin_who_raises_the_quota_lets_the_upload_through()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var sam = photos.Sam;
        await App.Send<Result>(new SetHouseholdStorageQuota(Guid.NewGuid(), sam.HouseholdId, 1));
        await App.UsePortAsync<HouseholdFiles, BlobId>(files =>
            files.StoreAsync(
                sam.HouseholdId,
                new Blob(new byte[Mb], "application/octet-stream"),
                BlobKind.Photo
            )
        );
        var refused = await photos.AddAsync(GeneratedPictures.CreatePng(64, 64));

        await App.Send<Result>(new SetHouseholdStorageQuota(Guid.NewGuid(), sam.HouseholdId, 2));
        var accepted = await photos.AddAsync(GeneratedPictures.CreatePng(64, 64));

        await Assert.That(refused.IsFailed).IsTrue();
        await Assert.That(accepted.IsSuccess).IsTrue();
    }

    [Test]
    public async Task At_the_quota_a_file_import_is_refused_and_nothing_is_stored_or_started()
    {
        var sam = await CreateHouseholdWithQuotaAsync(1, Mb);

        var started = await App.Send<Result<Import>>(
            new StartFileImport(sam, "stew.pdf", DocumentFixtures.CreateStewPdf())
        );

        await Assert.That(started.Errors.Single()).IsTypeOf<StorageQuotaReached>();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
        await Assert.That(await GetUsedBytesAsync(sam)).IsEqualTo(Mb);
        await Assert
            .That((await App.Send<IReadOnlyList<Import>>(new ListImports(sam))).Count)
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_page_the_browser_sent_and_pasted_text_are_kept_at_the_quota()
    {
        var sam = await CreateHouseholdWithQuotaAsync(1, Mb);

        var page = await App.Send<Result<Import>>(
            new StartPageImport(
                sam,
                "https://example.test/pancakes",
                Encoding.UTF8.GetBytes(ImportScenes.CreatePancakesHtml())
            )
        );
        var text = await App.Send<Result<Import>>(
            new StartImport(sam, null, "Toast\n\nIngredients\n2 slices bread\n\nMethod\n1. Toast.")
        );

        await Assert.That(page.IsSuccess).IsTrue();
        await Assert.That(text.IsSuccess).IsTrue();
    }

    [Test]
    public async Task At_the_quota_a_web_pages_photo_is_not_copied_and_the_recipe_is_saved_without_it()
    {
        var sam = await CreateHouseholdWithQuotaAsync(1, Mb);
        var picture = App.Pages.CreateUrl("p.jpg");
        App.Pages.ServeImage(picture, GeneratedPictures.CreatePng(1200, 800));
        var address = App.Pages.CreateUrl();
        App.Pages.Serve(
            address,
            new FetchedPage(
                Encoding.UTF8.GetBytes(
                    RecipePageHtml.BuildRecipePage(
                        "Buttermilk Pancakes",
                        ["1 1/2 cups flour, sifted", "2 eggs"],
                        ["Whisk.", "Fry."],
                        image: picture.AbsoluteUri
                    )
                ),
                address,
                "text/html"
            )
        );

        var started = await ImportScenes.StartImportAsync(App, sam, address);
        Import? import = null;
        await Eventually.MustHoldAsync(
            async () =>
            {
                import = await ImportScenes.ReadAsync(App, sam, started.Id);
                return import.Status is not (ImportStatus.Queued or ImportStatus.Fetched)
                    && import.Image?.State != ImportImageState.Fetching;
            },
            "the import to be drafted with its photo no longer being fetched"
        );

        await Assert.That(import!.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Title).IsEqualTo("Buttermilk Pancakes");
        await Assert.That(import.Image!.State).IsEqualTo(ImportImageState.Failed);
        await Assert.That(import.Image.Failure).IsEqualTo(ImportImageFailure.StorageFull);
        await Assert.That(import.Image.Blobs).IsEmpty();
        var saved = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Pancakes",
                [
                    new IngredientGroupInput(
                        null,
                        [new IngredientLineInput("2 eggs", 2, 1, null, "eggs", null)]
                    ),
                ],
                [new StepGroupInput(null, [new("Whisk.")])],
                import.Id,
                KeepPhoto: true
            )
        );
        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(saved.Value.Photo).IsNull();
    }

    [Test]
    public async Task An_archive_larger_than_what_is_left_is_refused_before_it_starts()
    {
        var zip = Zip();
        var sam = await CreateHouseholdWithQuotaAsync(1, Mb - zip.Length + 1);

        var started = await App.StartRestoreAsync(sam, zip);

        await Assert.That(started.Errors.Single()).IsTypeOf<StorageQuotaReached>();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
        await Assert
            .That(await App.Send<IReadOnlyList<ArchiveRestore>>(new ListArchiveRestores(sam)))
            .IsEmpty();
    }

    [Test]
    public async Task An_archive_no_larger_than_what_is_left_is_restored_to_the_end()
    {
        var zip = Zip();
        var sam = await CreateHouseholdWithQuotaAsync(1, Mb - zip.Length);

        var started = await App.StartRestoreAsync(sam, zip);

        await Assert.That(started.IsSuccess).IsTrue();
        var done = await App.WaitUntilSettledAsync(sam, started.Value.Id);
        await Assert.That(done.Status).IsEqualTo(ArchiveRestoreStatus.Done);
    }
}
