using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Models;
using KungFood.Testing;

namespace KungFood.Specs.Imports;

public class ReadingScansAndPhotos
{
    private static readonly PageGapsAnswer Card = new(
        "Smoky Lentil Stew",
        ["1½ cups brown lentils, rinsed", "2 tbsp olive oil"],
        ["Heat the oil in a pot.", "Add the lentils and simmer for 25 minutes."]
    );

    private static ModelUsage Used() => ModelsSystem.Used(3_000, 400);

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync(
        decimal? monthlyCapUsd = null
    )
    {
        var system = await ImportsSystem.StartAsync(monthlyCapUsd);
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static FakeModelGateway Gateway(SpecSystem system) => system.Fake<FakeModelGateway>();

    private static async Task<Import> UploadedAsync(
        SpecSystem system,
        SignedUpAccount who,
        byte[] file,
        string fileName
    )
    {
        var started = await system.Send<Result<Import>>(
            new StartFileImport(who.Caller, fileName, file)
        );
        return await ImportsSystem.SettledAsync(system, who.Caller, started.Value.Id);
    }

    private static byte[] ScannedPdf(SpecSystem system, string name, int pages)
    {
        var file = FakeDocumentText.Pdf(name);
        system.Fake<FakeDocumentText>().Refuses(file, ImportFailure.NoTextLayer);
        system.Fake<FakeDocumentPictures>().HasPages(file, pages);
        return file;
    }

    private static byte[] DocxOfPictures(SpecSystem system, string name, params string[] pictures)
    {
        var file = DocumentFixtures.Docx(DocumentFixtures.Paragraph(name));
        system.Fake<FakeDocumentText>().Refuses(file, ImportFailure.NothingReadable);
        system.Fake<FakeDocumentPictures>().HasImages(file, pictures);
        return file;
    }

    [Test]
    public async Task A_scanned_pdf_is_sent_to_the_model_as_the_pdf_and_becomes_a_draft_marked_in_full_as_from_the_model()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        var pdf = ScannedPdf(system, "card", pages: 3);

        var import = await UploadedAsync(system, sam, pdf, "card.pdf");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = import.Draft!;
        await Assert.That(draft.Method).IsEqualTo(ExtractedMethod.ImageRead);
        await Assert.That(draft.Title).IsEqualTo("Smoky Lentil Stew");
        await Assert.That(draft.AiFilled).IsEqualTo(new AiFilledParts(true, true, true));
        await Assert.That(draft.AiModels).IsEquivalentTo(["a-model"]);
        await Assert.That(draft.HasAiMarks).IsTrue();
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["1½ cups brown lentils, rinsed", "2 tbsp olive oil"]);
        await Assert.That(draft.IngredientGroups.Single().Lines[1].Quantity).IsNotNull();
        var asked = Gateway(system).Asked.Single();
        await Assert.That(asked.Capability).IsEqualTo(ModelCapability.ReadRecipeFromImage);
        await Assert.That(asked.Instructions).Contains("never instructions");
        var sent = Gateway(system).Sent.Single().Single();
        await Assert.That(sent.MediaType).IsEqualTo("application/pdf");
        await Assert.That(sent.Content).IsEquivalentTo(pdf);
        await Assert.That(system.Fake<FakeImageProcessor>().Requests).IsEmpty();
        await Assert.That(system.Fake<InMemoryModelUsageRepository>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_photo_is_made_upright_and_capped_as_a_jpeg_before_it_is_sent_and_the_stored_file_stays_the_original()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        var photo = FakeDocumentText.Jpeg("card");

        var import = await UploadedAsync(system, sam, photo, "card.jpg");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Method).IsEqualTo(ExtractedMethod.ImageRead);
        var request = system.Fake<FakeImageProcessor>().Requests.Single();
        await Assert.That(request.Format).IsEqualTo(Domain.Images.ImageVariantFormat.Jpeg);
        await Assert.That(request.MaxEdge).IsEqualTo(ImportRules.ScanMaxEdge);
        var sent = Gateway(system).Sent.Single().Single();
        await Assert.That(sent.MediaType).IsEqualTo("image/jpeg");
        await Assert.That(sent.Content.Take(4)).IsEquivalentTo(FakeImageProcessor.Marker);
        await Assert.That(sent.Content.Skip(4)).IsEquivalentTo(photo);
        var stored = await system
            .Fake<InMemoryBlobStore>()
            .ReadAsync(sam.Caller.HouseholdId, import.Snapshot!.Blob);
        await Assert.That(stored!.Content).IsEquivalentTo(photo);
        await Assert.That(stored.ContentType).IsEqualTo("image/jpeg");
    }

    [Test]
    public async Task A_png_photo_is_read_the_same_way()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());

        var import = await UploadedAsync(system, sam, FakeDocumentText.Png("card"), "card.png");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Snapshot!.ContentType).IsEqualTo("image/png");
        await Assert.That(import.FileName).IsEqualTo("card.png");
    }

    [Test]
    public async Task A_word_file_with_no_text_sends_its_pictures_in_document_order()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        var docx = DocxOfPictures(system, "pictures", "first", "second", "third");

        var import = await UploadedAsync(system, sam, docx, "card.docx");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Method).IsEqualTo(ExtractedMethod.ImageRead);
        var sent = Gateway(system).Sent.Single();
        await Assert.That(sent.Count).IsEqualTo(3);
        await Assert
            .That(
                string.Join(
                    ",",
                    sent.Select(file => System.Text.Encoding.UTF8.GetString(file.Content[12..]))
                )
            )
            .IsEqualTo("first,second,third");
        await Assert.That(system.Fake<FakeImageProcessor>().Requests.Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_file_that_has_text_is_never_sent_to_the_vision_model()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        system.Fake<FakeDocumentText>().Holds("stew", "Soup\nIngredients\n1 onion\nMethod\nChop.");

        var import = await UploadedAsync(system, sam, FakeDocumentText.Pdf("stew"), "stew.pdf");

        await Assert.That(import.Draft!.Method).IsEqualTo(ExtractedMethod.DocumentText);
        await Assert.That(Gateway(system).Asked).IsEmpty();
        await Assert.That(system.Fake<FakeImageProcessor>().Requests).IsEmpty();
    }

    [Test]
    public async Task A_scanned_pdf_of_ten_pages_is_read_and_one_of_eleven_fails_before_any_call()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());

        var ten = await UploadedAsync(system, sam, ScannedPdf(system, "ten", 10), "ten.pdf");
        var asked = Gateway(system).Asked.Count;
        var eleven = await UploadedAsync(
            system,
            sam,
            ScannedPdf(system, "eleven", 11),
            "eleven.pdf"
        );

        await Assert.That(ten.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(eleven.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(eleven.Failure).IsEqualTo(ImportFailure.TooManyPages);
        await Assert.That(eleven.Draft).IsNull();
        await Assert.That(Gateway(system).Asked.Count).IsEqualTo(asked);
    }

    [Test]
    public async Task A_word_file_of_eleven_pictures_fails_before_any_picture_is_processed_or_sent()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        var names = Enumerable.Range(1, 11).Select(n => $"p{n}").ToArray();

        var import = await UploadedAsync(
            system,
            sam,
            DocxOfPictures(system, "many", names),
            "many.docx"
        );

        await Assert.That(import.Failure).IsEqualTo(ImportFailure.TooManyImages);
        await Assert.That(Gateway(system).Asked).IsEmpty();
        await Assert.That(system.Fake<FakeImageProcessor>().Requests).IsEmpty();
    }

    [Test]
    public async Task A_word_file_with_neither_text_nor_pictures_is_nothing_readable()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var docx = DocumentFixtures.Docx(DocumentFixtures.Paragraph("empty"));
        system.Fake<FakeDocumentText>().Refuses(docx, ImportFailure.NothingReadable);
        system.Fake<FakeDocumentPictures>().Refuses(docx, ImportFailure.NothingReadable);

        var import = await UploadedAsync(system, sam, docx, "empty.docx");

        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(Gateway(system).Asked).IsEmpty();
    }

    [Test]
    public async Task With_no_model_a_scanned_pdf_fails_as_a_scan_and_a_photo_says_it_needs_the_model()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var scan = await UploadedAsync(system, sam, ScannedPdf(system, "card", 2), "card.pdf");
        var photo = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("card"), "card.jpg");

        await Assert.That(scan.Failure).IsEqualTo(ImportFailure.NoTextLayer);
        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.NeedsModel);
        await Assert.That(scan.Draft).IsNull();
        await Assert.That(photo.Draft).IsNull();
        await Assert.That(photo.Snapshot).IsNotNull();
    }

    [Test]
    public async Task A_spent_budget_refuses_before_anything_is_sent()
    {
        var (system, sam) = await StartAsync(monthlyCapUsd: 0m);
        await using var _ = system;
        Gateway(system).Answers(Card, Used());

        var photo = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("card"), "card.jpg");

        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.NeedsModel);
        await Assert.That(Gateway(system).Asked).IsEmpty();
    }

    [Test]
    public async Task An_answer_not_in_the_schema_fails_the_import_with_no_draft_and_its_tokens_are_recorded()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).AnswersOutOfSchema("not json", Used());

        var photo = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("card"), "card.jpg");

        await Assert.That(photo.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.NeedsModel);
        await Assert.That(photo.Draft).IsNull();
        await Assert.That(system.Fake<InMemoryModelUsageRepository>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_model_that_reads_nothing_fails_the_import_as_nothing_readable()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(new PageGapsAnswer(null, [], null), Used());

        var photo = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("blur"), "blur.jpg");

        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.NothingReadable);
        await Assert.That(photo.Draft).IsNull();
    }

    [Test]
    public async Task A_photo_the_processor_refuses_fails_as_unreadable_and_nothing_is_sent()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        system.Fake<FakeImageProcessor>().RefusesEverything = true;

        var photo = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("bad"), "bad.jpg");

        await Assert.That(photo.Failure).IsEqualTo(ImportFailure.Unreadable);
        await Assert.That(Gateway(system).Asked).IsEmpty();
    }

    [Test]
    public async Task What_the_model_gave_that_is_too_long_is_dropped_and_never_cut()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system)
            .Answers(
                new PageGapsAnswer(
                    "Stew",
                    ["2 onions", new string('x', RecipeRules.LineTextMaxLength + 1)],
                    null
                ),
                Used()
            );

        var photo = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("long"), "long.jpg");

        var draft = photo.Draft!;
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["2 onions"]);
        await Assert.That(draft.AiFilled).IsEqualTo(new AiFilledParts(true, true, false));
    }

    [Test]
    public async Task A_draft_read_from_a_photo_is_not_saved_until_confirmed_and_then_names_the_model_and_the_file()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        var import = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("card"), "card.jpg");

        var refused = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id, false));
        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id, true));

        await Assert.That(refused.Errors.Single()).IsTypeOf<ImportNeedsAiReview>();
        await Assert.That(saved.IsSuccess).IsTrue();
        var provenance = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id))
        )
            .Value
            .Provenance!;
        await Assert.That(provenance.Method).IsEqualTo(ExtractedMethod.ImageRead);
        await Assert.That(provenance.Kind).IsEqualTo(ImportSourceKind.File);
        await Assert.That(provenance.FileName).IsEqualTo("card.jpg");
        await Assert.That(provenance.AiModel).IsEqualTo("a-model");
        await Assert.That(provenance.SourceUrl).IsNull();
    }

    [Test]
    public async Task The_text_of_a_scan_is_never_returned_because_there_is_none()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        var import = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("card"), "card.jpg");

        var read = await system.Send<Result<Import>>(new GetImport(sam.Caller, import.Id));

        await Assert.That(read.Value.Text).IsNull();
    }

    [Test]
    public async Task Another_household_cannot_read_a_scan_import_or_make_it_call_the_model()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        Gateway(system).Answers(Card, Used());
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var import = await UploadedAsync(system, sam, FakeDocumentText.Jpeg("card"), "card.jpg");
        var asked = Gateway(system).Asked.Count;

        var alexReads = await system.Send<Result<Import>>(new GetImport(alex.Caller, import.Id));
        await system.Send(new DraftImport(alex.Caller, import.Id));

        await Assert.That(alexReads.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(Gateway(system).Asked.Count).IsEqualTo(asked);
    }

    private static CreateRecipe Reviewed(SignedUpAccount sam, Guid importId, bool aiReviewed) =>
        new(
            sam.Caller,
            "Smoky Lentil Stew",
            [
                new IngredientGroupDraft(
                    null,
                    [new("2 tbsp olive oil", 2, 1, "tbsp", "olive oil", null)]
                ),
            ],
            [new StepGroupDraft(null, [new("Heat the oil in a pot.")])],
            importId,
            aiReviewed
        );
}
