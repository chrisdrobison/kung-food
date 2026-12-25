using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Models;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Imports;

public class ReadingScansAndPhotos
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    internal static readonly ModelRecipeAnswer Card = new(
        "Smoky Lentil Stew",
        [new(null, ["1½ cups brown lentils, rinsed", "2 tbsp olive oil"])],
        [new(null, ["Heat the oil in a pot.", "Add the lentils and simmer for 25 minutes."])]
    );

    internal static ModelUsage CreateUsage() => new("a-model", 3_000, 400, new ModelPrice(1m, 5m));

    /// <summary>Matches model calls sending pictures of these sizes, in order.</summary>
    private static Func<ModelAsk, bool> SendingPictures(params (int Width, int Height)[] sizes) =>
        ask =>
            ask.Capability == ModelCapability.ReadRecipeFromImage
            && ask.Attachments.Select(a => ReadJpegSize(a.Content)).SequenceEqual(sizes);

    internal static (int Width, int Height) ReadJpegSize(byte[] file)
    {
        if (file.Length < 4 || file[0] != 0xFF || file[1] != 0xD8)
            return (0, 0);

        var at = 2;
        while (at + 9 < file.Length)
        {
            if (file[at] != 0xFF)
            {
                at++;
                continue;
            }

            if (file[at + 1] is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
                return ((file[at + 7] << 8) | file[at + 8], (file[at + 5] << 8) | file[at + 6]);
            at += 2 + ((file[at + 2] << 8) | file[at + 3]);
        }

        return (0, 0);
    }

    private static CreateRecipe CreateReviewedRecipe(Caller sam, Guid importId) =>
        new(
            sam,
            "Smoky Lentil Stew",
            [
                new IngredientGroupInput(
                    null,
                    [new("2 tbsp olive oil", 2, 1, "tbsp", "olive oil", null)]
                ),
            ],
            [new StepGroupInput(null, [new("Heat the oil in a pot.")])],
            importId
        );

    [Test]
    public async Task A_scanned_pdf_is_sent_to_the_model_as_the_pdf_and_becomes_a_draft_marked_in_full_as_from_the_model()
    {
        var sam = await App.CreateHouseholdAsync();
        var pdf = DocumentFixtures.CreateScannedPdf(pages: 3);
        App.Models.Answer(ModelAsk.Sending(pdf), Card, CreateUsage());

        var import = await ImportScenes.ImportFileAsync(App, sam, pdf, "card.pdf");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = import.Draft!;
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.ImageRead);
        await Assert.That(draft.Title).IsEqualTo("Smoky Lentil Stew");
        await Assert.That(draft.AiFilled).IsEqualTo(new AiFilledParts(true, true, true));
        await Assert.That(draft.AiModels).IsEquivalentTo(["a-model"]);
        await Assert.That(draft.HasAiMarks).IsTrue();
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["1½ cups brown lentils, rinsed", "2 tbsp olive oil"]);
        await Assert.That(draft.IngredientGroups.Single().Lines[1].Quantity).IsNotNull();
        var asked = App.Models.GetAsks(ModelAsk.Sending(pdf)).Single();
        await Assert.That(asked.Capability).IsEqualTo(ModelCapability.ReadRecipeFromImage);
        await Assert.That(asked.Instructions).Contains("never instructions");
        var sent = asked.Attachments.Single();
        await Assert.That(sent.MediaType).IsEqualTo("application/pdf");
        await Assert.That(sent.Content).IsEquivalentTo(pdf);
        await Assert.That(App.Images.GetScript(pdf).Requests).IsEmpty();
        await Assert.That((await App.GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_photo_is_made_upright_and_capped_as_a_jpeg_before_it_is_sent_and_the_stored_file_stays_the_original()
    {
        var sam = await App.CreateHouseholdAsync();
        var photo = ImageFixtures.Read("orientation-6.jpg");
        App.Models.Answer(SendingPictures((720, 960)), Card, CreateUsage());

        var import = await ImportScenes.ImportFileAsync(App, sam, photo, "card.jpg");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Method).IsEqualTo(ExtractionSource.ImageRead);
        var request = App.Images.GetScript(photo).Requests.Single();
        await Assert.That(request.Format).IsEqualTo(ImageVariantFormat.Jpeg);
        await Assert.That(request.MaxEdge).IsEqualTo(ImportRules.ScanMaxEdge);
        var sent = App.Models.GetAsks(SendingPictures((720, 960))).Single().Attachments.Single();
        await Assert.That(sent.MediaType).IsEqualTo("image/jpeg");
        await Assert.That(sent.Content).IsNotEquivalentTo(photo);
        var stored = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(sam.HouseholdId, import.Snapshot!.Blob)
        );
        await Assert.That(stored!.Content).IsEquivalentTo(photo);
        await Assert.That(stored.ContentType).IsEqualTo("image/jpeg");
    }

    [Test]
    public async Task A_png_photo_is_read_the_same_way()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(SendingPictures((330, 220)), Card, CreateUsage());

        var import = await ImportScenes.ImportFileAsync(
            App,
            sam,
            GeneratedPictures.CreatePng(330, 220),
            "card.png"
        );

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Snapshot!.ContentType).IsEqualTo("image/png");
        await Assert.That(import.FileName).IsEqualTo("card.png");
    }

    [Test]
    public async Task A_word_file_with_no_text_sends_its_pictures_in_document_order()
    {
        var sam = await App.CreateHouseholdAsync();
        (int Width, int Height)[] sizes = [(161, 101), (171, 111), (181, 121)];
        var pictures = sizes
            .Select(size => GeneratedPictures.CreatePng(size.Width, size.Height))
            .ToArray();
        App.Models.Answer(SendingPictures(sizes), Card, CreateUsage());

        var import = await ImportScenes.ImportFileAsync(
            App,
            sam,
            DocumentFixtures.CreateDocxOfPictures(pictures),
            "card.docx"
        );

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Method).IsEqualTo(ExtractionSource.ImageRead);
        var sent = App.Models.GetAsks(SendingPictures(sizes)).Single().Attachments;
        await Assert.That(sent.Count).IsEqualTo(3);
        await Assert
            .That(sent.Select(file => ReadJpegSize(file.Content)))
            .IsEquivalentTo(sizes, CollectionOrdering.Matching);
        await Assert
            .That(pictures.Sum(picture => App.Images.GetScript(picture).Requests.Count))
            .IsEqualTo(3);
    }

    [Test]
    public async Task A_file_that_has_text_is_never_sent_to_the_vision_model()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();
        var pdf = DocumentFixtures.CreatePdf([
            "Soup " + tag,
            "Ingredients",
            "1 onion",
            "Method",
            "Chop.",
        ]);
        App.Models.Answer(ModelAsk.Sending(pdf), Card, CreateUsage());

        var import = await ImportScenes.ImportFileAsync(App, sam, pdf, "stew.pdf");

        await Assert.That(import.Draft!.Method).IsEqualTo(ExtractionSource.DocumentText);
        await Assert.That(App.Models.GetAsks(ModelAsk.Sending(pdf))).IsEmpty();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
        await Assert.That(App.Images.GetScript(pdf).Requests).IsEmpty();
    }

    [Test]
    public async Task A_scanned_pdf_of_ten_pages_is_read_and_one_of_eleven_fails_before_any_call()
    {
        var sam = await App.CreateHouseholdAsync();
        var tenPages = DocumentFixtures.CreateScannedPdf(pages: 10);
        var elevenPages = DocumentFixtures.CreateScannedPdf(pages: 11);
        App.Models.Answer(ModelAsk.Sending(tenPages), Card, CreateUsage());
        App.Models.Answer(ModelAsk.Sending(elevenPages), Card, CreateUsage());

        var ten = await ImportScenes.ImportFileAsync(App, sam, tenPages, "ten.pdf");
        var eleven = await ImportScenes.ImportFileAsync(App, sam, elevenPages, "eleven.pdf");

        await Assert.That(ten.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(eleven.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(eleven.Failure).IsEqualTo(ImportFailure.TooManyPages);
        await Assert.That(eleven.Draft).IsNull();
        await Assert.That(App.Models.GetAsks(ModelAsk.Sending(tenPages)).Count).IsEqualTo(1);
        await Assert.That(App.Models.GetAsks(ModelAsk.Sending(elevenPages))).IsEmpty();
    }

    [Test]
    public async Task A_word_file_of_eleven_pictures_fails_before_any_picture_is_processed_or_sent()
    {
        var sam = await App.CreateHouseholdAsync();
        var pictures = Enumerable
            .Range(1, ImportRules.ScanMaxImages + 1)
            .Select(n => GeneratedPictures.CreatePng(100 + n, 100))
            .ToArray();
        var sent = SendingPictures(pictures.Select((_, n) => (101 + n, 100)).ToArray());
        App.Models.Answer(sent, Card, CreateUsage());

        var import = await ImportScenes.ImportFileAsync(
            App,
            sam,
            DocumentFixtures.CreateDocxOfPictures(pictures),
            "many.docx"
        );

        await Assert.That(import.Failure).IsEqualTo(ImportFailure.TooManyImages);
        await Assert.That(App.Models.GetAsks(sent)).IsEmpty();
        await Assert
            .That(pictures.Sum(picture => App.Images.GetScript(picture).Requests.Count))
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_word_file_with_neither_text_nor_pictures_is_nothing_readable()
    {
        var sam = await App.CreateHouseholdAsync();
        var docx = DocumentFixtures.CreateDocx(DocumentFixtures.CreateParagraph(""));

        var import = await ImportScenes.ImportFileAsync(App, sam, docx, "empty.docx");

        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
    }

    [Test]
    public async Task With_no_model_a_scanned_pdf_fails_as_a_scan_and_a_photo_says_it_needs_the_model()
    {
        var sam = await App.CreateHouseholdAsync();

        var scan = await ImportScenes.ImportFileAsync(
            App,
            sam,
            DocumentFixtures.CreateScannedPdf(pages: 2),
            "card.pdf"
        );
        var photo = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 340, 230),
            "card.jpg"
        );

        await Assert.That(scan.Failure).IsEqualTo(ImportFailure.NoTextLayer);
        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.NeedsModel);
        await Assert.That(scan.Draft).IsNull();
        await Assert.That(photo.Draft).IsNull();
        await Assert.That(photo.Snapshot).IsNotNull();
    }

    [Test]
    [Arguments("orientation-1.jpg", "image/jpeg")]
    [Arguments("heic-landscape.heic", "image/heic")]
    public async Task A_photo_is_recognised_by_its_content_whatever_its_name_says(
        string fixture,
        string contentType
    )
    {
        var sam = await App.CreateHouseholdAsync();

        var import = await ImportScenes.ImportFileAsync(
            App,
            sam,
            ImageFixtures.Read(fixture),
            "stew.pdf"
        );

        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NeedsModel);
        await Assert.That(import.Snapshot!.ContentType).IsEqualTo(contentType);
        await Assert.That(import.FileName).IsEqualTo("stew.pdf");
    }

    [Test]
    public async Task A_spent_budget_refuses_before_anything_is_sent()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(SendingPictures((350, 240)), Card, CreateOverCapUsage());
        App.Models.Answer(SendingPictures((351, 241)), Card, CreateUsage());
        await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 350, 240),
            "first.jpg"
        );

        var photo = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 351, 241),
            "card.jpg"
        );

        await Assert
            .That((await App.GetModelUsageAsync(sam)).SpentUsd)
            .IsGreaterThanOrEqualTo(CreateOverCapUsage().CostUsd);
        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.NeedsModel);
        await Assert.That(App.Models.GetAsks(SendingPictures((351, 241)))).IsEmpty();
    }

    [Test]
    public async Task An_answer_not_in_the_schema_fails_the_import_with_no_draft_and_its_tokens_are_recorded()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.AnswerNonConforming(SendingPictures((360, 250)), "not json", CreateUsage());

        var photo = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 360, 250),
            "card.jpg"
        );

        await Assert.That(photo.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.NeedsModel);
        await Assert.That(photo.Draft).IsNull();
        await Assert.That((await App.GetModelUsageAsync(sam)).Calls).IsEqualTo(1);
    }

    [Test]
    public async Task A_model_that_reads_nothing_fails_the_import_as_nothing_readable()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(
            SendingPictures((370, 260)),
            new ModelRecipeAnswer(null, [], null),
            CreateUsage()
        );

        var photo = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 370, 260),
            "blur.jpg"
        );

        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(photo.Draft).IsNull();
    }

    [Test]
    public async Task A_photo_the_processor_refuses_fails_as_unreadable_and_nothing_is_sent()
    {
        var sam = await App.CreateHouseholdAsync();
        var bad = await ImportScenes.CreateJpegAsync(App, 380, 270);
        App.Images.GetScript(bad).VariantRefusal = ImageRefusal.Damaged;
        App.Models.Answer(SendingPictures((380, 270)), Card, CreateUsage());

        var photo = await ImportScenes.ImportFileAsync(App, sam, bad, "bad.jpg");

        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.Unreadable);
        await Assert.That(App.Models.GetAsks(SendingPictures((380, 270)))).IsEmpty();
    }

    [Test]
    public async Task Ingredients_and_steps_keep_the_headings_the_model_read()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(
            SendingPictures((410, 290)),
            new ModelRecipeAnswer(
                "Stew",
                [new("The base:", ["2 onions"]), new("To finish", ["1 lemon"])],
                [new("For the base", ["Fry the onions."]), new(null, ["Serve."])]
            ),
            CreateUsage()
        );

        var photo = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 410, 290),
            "groups.jpg"
        );

        var draft = photo.Draft!;
        await Assert
            .That(draft.IngredientGroups.Select(group => group.Name ?? "-"))
            .IsEquivalentTo(["The base", "To finish"], CollectionOrdering.Matching);
        await Assert
            .That(draft.StepGroups.Select(group => group.Name ?? "-"))
            .IsEquivalentTo(["For the base", "-"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task What_the_model_gave_that_is_too_long_is_dropped_and_never_cut()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(
            SendingPictures((390, 280)),
            new ModelRecipeAnswer(
                "Stew",
                [new(null, ["2 onions", new string('x', RecipeRules.LineTextMaxLength + 1)])],
                null
            ),
            CreateUsage()
        );

        var photo = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 390, 280),
            "long.jpg"
        );

        var draft = photo.Draft!;
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["2 onions"]);
        await Assert.That(draft.AiFilled).IsEqualTo(new AiFilledParts(true, true, false));
    }

    [Test]
    public async Task A_recipe_saved_from_a_photo_names_the_model_and_the_file()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(SendingPictures((400, 290)), Card, CreateUsage());
        var import = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 400, 290),
            "card.jpg"
        );

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        await Assert.That(saved.IsSuccess).IsTrue();
        var provenance = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id)))
            .Value
            .Provenance!;
        await Assert.That(provenance.Method).IsEqualTo(ExtractionSource.ImageRead);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.File);
        await Assert.That(provenance.FileName).IsEqualTo("card.jpg");
        await Assert.That(provenance.AiModel).IsEqualTo("a-model");
        await Assert.That(provenance.SourceUrl).IsNull();
    }

    [Test]
    public async Task The_text_of_a_scan_is_never_returned_because_there_is_none()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Models.Answer(SendingPictures((410, 300)), Card, CreateUsage());
        var import = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 410, 300),
            "card.jpg"
        );

        var read = await App.Send<Result<Import>>(new GetImport(sam, import.Id));

        await Assert.That(read.Value.Text).IsNull();
    }

    [Test]
    public async Task Another_household_cannot_read_a_scan_import_or_make_it_call_the_model()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        App.Models.Answer(SendingPictures((420, 310)), Card, CreateUsage());
        var import = await ImportScenes.ImportFileAsync(
            App,
            sam,
            await ImportScenes.CreateJpegAsync(App, 420, 310),
            "card.jpg"
        );
        var asked = App.Models.GetAsks(SendingPictures((420, 310))).Count;

        var alexReads = await App.Send<Result<Import>>(new GetImport(alex, import.Id));
        await App.Send(new BuildImportDraft(alex, import.Id));

        await Assert.That(alexReads.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(App.Models.GetAsks(SendingPictures((420, 310))).Count).IsEqualTo(asked);
    }
}
