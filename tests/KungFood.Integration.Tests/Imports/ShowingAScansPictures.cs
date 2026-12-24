using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

public class ShowingAScansPictures
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static Func<ModelAsk, bool> SendingFirstPicture(int width, int height) =>
        ask =>
            ask.Capability == Domain.Models.ModelCapability.ReadRecipeFromImage
            && ReadingScansAndPhotos.ReadJpegSize(ask.Attachments[0].Content) == (width, height);

    private void AnswerForPicture(int width, int height) =>
        App.Models.Answer(
            SendingFirstPicture(width, height),
            ReadingScansAndPhotos.Card,
            ReadingScansAndPhotos.CreateUsage()
        );

    private async Task<Import> ImportPhotoAsync(Caller who, int width, int height)
    {
        AnswerForPicture(width, height);
        var photo = await ImportScenes.CreateJpegAsync(App, width, height);
        return await ImportScenes.ImportFileAsync(App, who, photo, "card.jpg");
    }

    private Task<Result<Blob>> ReadPictureAsync(Caller who, Guid importId, int index) =>
        App.Send<Result<Blob>>(new GetImportSourcePicture(who, importId, index));

    private async Task AssertNoPictureAsync(Caller who, Guid importId, int index = 0)
    {
        var picture = await ReadPictureAsync(who, importId, index);

        await Assert.That(picture.HasError<NoSuchImportSourcePicture>()).IsTrue();
    }

    private async Task<int> CountPicturesAsync(Caller who, Guid importId) =>
        (await ImportScenes.ReadAsync(App, who, importId)).SourcePictures;

    private static bool HoldsExif(byte[] file) => file.AsSpan().IndexOf("Exif"u8) >= 0;

    [Test]
    [Arguments("rotated-6-12mp.jpg", 1500, 2000)]
    [Arguments("heic-portrait-rotated.heic", 1506, 2000)]
    public async Task A_photo_is_shown_upright_capped_as_a_jpeg_with_no_metadata(
        string fixture,
        int width,
        int height
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var photo = ImageFixtures.Read(fixture);
        await Assert.That(HoldsExif(photo)).IsTrue();
        AnswerForPicture(width, height);
        var import = await ImportScenes.ImportFileAsync(App, sam, photo, fixture);

        var picture = (await ReadPictureAsync(sam, import.Id, 0)).Value;

        await Assert.That(await CountPicturesAsync(sam, import.Id)).IsEqualTo(1);
        await Assert.That(picture.ContentType).IsEqualTo("image/jpeg");
        await Assert
            .That(ReadingScansAndPhotos.ReadJpegSize(picture.Content))
            .IsEqualTo((width, height));
        await Assert.That(HoldsExif(picture.Content)).IsFalse();
        await Assert.That(picture.Content.AsSpan().SequenceEqual(photo)).IsFalse();
    }

    [Test]
    public async Task A_word_file_of_pictures_shows_each_in_document_order_and_no_more()
    {
        var sam = await App.CreateHouseholdAsync();
        AnswerForPicture(541, 341);
        var docx = DocumentFixtures.CreateDocxOfPictures(
            GeneratedPictures.CreatePng(541, 341),
            GeneratedPictures.CreatePng(542, 342)
        );
        var import = await ImportScenes.ImportFileAsync(App, sam, docx, "card.docx");

        var first = (await ReadPictureAsync(sam, import.Id, 0)).Value;
        var second = (await ReadPictureAsync(sam, import.Id, 1)).Value;

        await Assert.That(await CountPicturesAsync(sam, import.Id)).IsEqualTo(2);
        var awaited = await App.Send<Result<Import>>(
            new AwaitImport(sam, import.Id, TimeSpan.FromSeconds(1))
        );
        await Assert.That(awaited.Value.SourcePictures).IsEqualTo(2);
        await Assert.That(ReadingScansAndPhotos.ReadJpegSize(first.Content)).IsEqualTo((541, 341));
        await Assert.That(ReadingScansAndPhotos.ReadJpegSize(second.Content)).IsEqualTo((542, 342));
        await AssertNoPictureAsync(sam, import.Id, 2);
        await AssertNoPictureAsync(sam, import.Id, -1);
    }

    [Test]
    public async Task A_scanned_pdf_has_no_picture_to_show()
    {
        var sam = await App.CreateHouseholdAsync();
        var pdf = DocumentFixtures.CreateScannedPdf(pages: 5);
        App.Models.Answer(
            ModelAsk.Sending(pdf),
            ReadingScansAndPhotos.Card,
            ReadingScansAndPhotos.CreateUsage()
        );
        var import = await ImportScenes.ImportFileAsync(App, sam, pdf, "card.pdf");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(await CountPicturesAsync(sam, import.Id)).IsEqualTo(0);
        await AssertNoPictureAsync(sam, import.Id);
    }

    [Test]
    public async Task An_import_not_read_from_pictures_has_none_to_show()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl("pancakes-shown");
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        var page = await ImportScenes.StartImportAsync(App, sam, url);
        var pasted = (
            await App.Send<Result<Import>>(
                new StartImport(sam, null, "Stew\nIngredients\n1 onion\nMethod\nChop.")
            )
        ).Value;
        var pdf = DocumentFixtures.CreatePdf([
            "Broth " + ImportScenes.CreateUniqueWord(),
            "Ingredients",
            "1 onion",
            "Method",
            "Chop.",
        ]);
        var file = await ImportScenes.ImportFileAsync(App, sam, pdf, "broth.pdf");

        foreach (var id in new[] { page.Id, pasted.Id, file.Id })
        {
            var settled = await ImportScenes.WaitUntilSettledAsync(App, sam, id);
            await Assert.That(settled.Status).IsEqualTo(ImportStatus.Drafted);
            await Assert.That(settled.SourcePictures).IsEqualTo(0);
            await AssertNoPictureAsync(sam, id);
        }
    }

    [Test]
    public async Task A_saved_import_and_one_whose_recipe_was_deleted_show_their_photo_no_more()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportPhotoAsync(sam, 551, 351);
        await Assert.That((await ReadPictureAsync(sam, import.Id, 0)).IsSuccess).IsTrue();

        var saved = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Smoky Lentil Stew",
                [
                    new IngredientGroupInput(
                        null,
                        [new("2 tbsp olive oil", 2, 1, "tbsp", "olive oil", null)]
                    ),
                ],
                [new StepGroupInput(null, [new("Heat the oil in a pot.")])],
                import.Id
            )
        );

        await Assert.That(await CountPicturesAsync(sam, import.Id)).IsEqualTo(0);
        await AssertNoPictureAsync(sam, import.Id);

        await App.Send<Result>(new DeleteRecipe(sam, saved.Value.Id));

        await Assert.That(await CountPicturesAsync(sam, import.Id)).IsEqualTo(0);
        await AssertNoPictureAsync(sam, import.Id);
    }

    [Test]
    public async Task A_discarded_import_shows_its_photo_no_more()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportPhotoAsync(sam, 552, 352);
        await Assert.That((await ReadPictureAsync(sam, import.Id, 0)).IsSuccess).IsTrue();

        await App.Send<Result>(new DiscardImport(sam, import.Id));

        await Assert.That(await CountPicturesAsync(sam, import.Id)).IsEqualTo(0);
        await AssertNoPictureAsync(sam, import.Id);
    }

    [Test]
    public async Task A_photo_still_being_read_or_that_failed_is_not_shown()
    {
        var sam = await App.CreateHouseholdAsync();
        var unread = await ImportScenes.CreateJpegAsync(App, 553, 353);
        var failed = await ImportScenes.ImportFileAsync(App, sam, unread, "card.jpg");
        var drafted = await ImportPhotoAsync(sam, 554, 354);
        var queued = drafted with
        {
            Id = Guid.CreateVersion7(),
            Status = ImportStatus.Queued,
            Draft = null,
        };
        await App.UsePortAsync<IImportRepository, bool>(async imports =>
        {
            await imports.AddAsync(sam.HouseholdId, queued);
            return true;
        });

        await Assert.That(failed.Status).IsEqualTo(ImportStatus.Failed);
        foreach (var id in new[] { failed.Id, queued.Id })
        {
            await Assert.That(await CountPicturesAsync(sam, id)).IsEqualTo(0);
            await AssertNoPictureAsync(sam, id);
        }
    }

    [Test]
    public async Task A_photo_whose_file_is_gone_is_not_shown()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportPhotoAsync(sam, 555, 355);
        await App.UsePortAsync<IBlobStore, bool>(async blobs =>
        {
            await blobs.RemoveAsync(sam.HouseholdId, import.Snapshot!.Blob);
            return true;
        });

        await AssertNoPictureAsync(sam, import.Id);
    }

    [Test]
    public async Task A_photo_the_processor_refuses_is_not_shown()
    {
        var sam = await App.CreateHouseholdAsync();
        AnswerForPicture(556, 356);
        var photo = await ImportScenes.CreateJpegAsync(App, 556, 356);
        var import = await ImportScenes.ImportFileAsync(App, sam, photo, "card.jpg");
        App.Images.GetScript(photo).VariantRefusal = ImageRefusal.Damaged;

        await AssertNoPictureAsync(sam, import.Id);
    }

    [Test]
    public async Task Another_households_picture_is_no_such_import()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var import = await ImportPhotoAsync(sam, 557, 357);

        var picture = await ReadPictureAsync(alex, import.Id, 0);

        await Assert.That(picture.HasError<NoSuchImport>()).IsTrue();
    }
}
