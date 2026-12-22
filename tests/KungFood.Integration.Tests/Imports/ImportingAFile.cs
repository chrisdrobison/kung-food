using System.Security.Cryptography;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

public class ImportingAFile
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static string[] CreateStewLines(string tag) =>
        [
            $"Smoky Lentil Stew {tag}",
            "Ingredients",
            "1 1/2 cups brown lentils, rinsed",
            "2 tbsp olive oil",
            "Method",
            "1. Heat the oil in a pot.",
            "2. Add the lentils and simmer for 25 minutes.",
        ];

    private async Task<Import> ImportFileAsync(
        Caller who,
        byte[] file,
        string? fileName = "stew.pdf"
    )
    {
        var started = await App.Send<Result<Import>>(new StartFileImport(who, fileName, file));
        return await ImportScenes.WaitUntilSettledAsync(App, who, started.Value.Id);
    }

    private static CreateRecipe CreateReviewedRecipe(Caller sam, Guid importId) =>
        new(
            sam,
            "Smoky Lentil Stew",
            [
                new IngredientGroupInput(
                    null,
                    [new IngredientLineInput("2 tbsp olive oil", 2, 1, "tbsp", "olive oil", null)]
                ),
            ],
            [new StepGroupInput(null, [new("Heat the oil in a pot.")])],
            importId
        );

    private async Task<int> CountQueuedImportsAsync(Caller who) =>
        (await App.Send<IReadOnlyList<Import>>(new ListImports(who))).Count;

    [Test]
    public async Task Starting_a_file_import_keeps_the_file_as_its_snapshot_and_queues_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var content = DocumentFixtures.CreateStewPdf();

        var started = await App.Send<Result<Import>>(
            new StartFileImport(sam, @"C:\Users\sam\Documents\  stew.pdf ", content)
        );

        var import = started.Value;
        await Assert.That(import.Kind).IsEqualTo(ImportSourceKind.File);
        await Assert.That(import.SourceUrl).IsNull();
        await Assert.That(import.FileName).IsEqualTo("stew.pdf");
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Queued);
        var snapshot = import.Snapshot!;
        await Assert.That(snapshot.FinalUrl).IsNull();
        await Assert.That(snapshot.ContentType).IsEqualTo("application/pdf");
        await Assert.That(snapshot.Size).IsEqualTo(content.Length);
        await Assert
            .That(snapshot.Sha256)
            .IsEqualTo(Convert.ToHexStringLower(SHA256.HashData(content)));
        var stored = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(sam.HouseholdId, snapshot.Blob)
        );
        await Assert.That(stored!.Content).IsEquivalentTo(content);
        await Assert.That(stored.ContentType).IsEqualTo("application/pdf");
    }

    [Test]
    public async Task The_text_taken_from_the_file_is_read_like_pasted_text_and_the_method_is_document_text()
    {
        var sam = await App.CreateHouseholdAsync();
        var tag = ImportScenes.CreateUniqueWord();

        var import = await ImportFileAsync(sam, DocumentFixtures.CreatePdf(CreateStewLines(tag)));

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = import.Draft!;
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.DocumentText);
        await Assert.That(draft.Title).IsEqualTo($"Smoky Lentil Stew {tag}");
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["1 1/2 cups brown lentils, rinsed", "2 tbsp olive oil"]);
        await Assert
            .That(draft.StepGroups.Single().Steps)
            .IsEquivalentTo([
                "Heat the oil in a pot.",
                "Add the lentils and simmer for 25 minutes.",
            ]);
        await Assert.That(draft.Unsplit).IsFalse();
        await Assert.That(App.Models.GetAsks(ModelAsk.Mentioning(tag))).IsEmpty();
    }

    [Test]
    public async Task Text_with_no_headings_is_drafted_unsplit_with_nothing_lost()
    {
        var sam = await App.CreateHouseholdAsync();
        string[] body = ["Stir a cup of lentils into two cups of water.", "Simmer for 25 minutes."];
        string[] lines = ["Smoky Lentil Stew", .. body];

        var import = await ImportFileAsync(sam, DocumentFixtures.CreatePdf(lines));

        var draft = import.Draft!;
        await Assert.That(draft.Unsplit).IsTrue();
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.DocumentText);
        await Assert
            .That(draft.StepGroups.Single().Steps)
            .IsEquivalentTo([string.Join('\n', body)]);
    }

    [Test]
    [Arguments(ImportFailure.NoTextLayer)]
    [Arguments(ImportFailure.Unreadable)]
    [Arguments(ImportFailure.PasswordProtected)]
    [Arguments(ImportFailure.TooLong)]
    public async Task A_file_whose_text_cannot_be_taken_out_fails_with_the_reason_and_keeps_the_file(
        ImportFailure reason
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var file = reason switch
        {
            ImportFailure.NoTextLayer => DocumentFixtures.CreateScannedPdf(),
            ImportFailure.Unreadable => DocumentFixtures.CreateCorruptPdf(),
            ImportFailure.PasswordProtected => DocumentFixtures.CreatePasswordProtectedPdf(),
            _ => DocumentFixtures.CreatePdf([.. Enumerable.Repeat(Array.Empty<string>(), 51)]),
        };

        var import = await ImportFileAsync(sam, file, "bad.pdf");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(reason);
        await Assert.That(import.Snapshot).IsNotNull();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
        await Assert
            .That(App.Models.GetAsks(ModelAsk.Sending(file)).Count)
            .IsEqualTo(reason == ImportFailure.NoTextLayer ? 1 : 0);
    }

    [Test]
    public async Task An_empty_file_is_refused_and_nothing_is_recorded_or_stored()
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(new StartFileImport(sam, "a.pdf", []));

        await Assert
            .That(started.HasError<ImportFileInvalid>(e => e.Reason == ImportFileReason.Empty))
            .IsTrue();
        await Assert.That(await CountQueuedImportsAsync(sam)).IsEqualTo(0);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    public async Task A_file_of_another_type_is_refused_whatever_its_name_says_and_nothing_is_stored()
    {
        var sam = await App.CreateHouseholdAsync();

        var notPdf = await App.Send<Result<Import>>(
            new StartFileImport(sam, "stew.pdf", "just some text"u8.ToArray())
        );
        var oldDoc = await App.Send<Result<Import>>(
            new StartFileImport(sam, "stew.docx", DocumentFixtures.CreateLegacyDoc())
        );
        var zip = await App.Send<Result<Import>>(
            new StartFileImport(sam, "stew.docx", DocumentFixtures.CreatePlainZip())
        );

        await Assert
            .That(
                notPdf.HasError<ImportFileInvalid>(e => e.Reason == ImportFileReason.NotSupported)
            )
            .IsTrue();
        await Assert
            .That(oldDoc.HasError<ImportFileInvalid>(e => e.Reason == ImportFileReason.LegacyWord))
            .IsTrue();
        await Assert
            .That(zip.HasError<ImportFileInvalid>(e => e.Reason == ImportFileReason.NotSupported))
            .IsTrue();
        await Assert.That(await CountQueuedImportsAsync(sam)).IsEqualTo(0);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    public async Task A_docx_is_recognised_by_its_content()
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(
            new StartFileImport(sam, "stew", DocumentFixtures.CreateStewDocx())
        );

        await Assert.That(started.IsSuccess).IsTrue();
        await Assert.That(started.Value.FileName).IsEqualTo("stew");
        await Assert
            .That(started.Value.Snapshot!.ContentType)
            .IsEqualTo(ImportFileTypes.DocxContentType);
    }

    [Test]
    public async Task A_file_over_the_limit_is_refused_and_one_at_the_limit_is_taken()
    {
        var sam = await App.CreateHouseholdAsync();
        var header = "%PDF-1.7 big"u8.ToArray();
        var over = new byte[ImportRules.FileMaxBytes + 1];
        var at = new byte[ImportRules.FileMaxBytes];
        header.CopyTo(over, 0);
        header.CopyTo(at, 0);

        var refused = await App.Send<Result<Import>>(new StartFileImport(sam, "a.pdf", over));
        var taken = await App.Send<Result<Import>>(new StartFileImport(sam, "a.pdf", at));

        await Assert.That(refused.HasError<ImportFileTooLarge>()).IsTrue();
        await Assert.That(taken.IsSuccess).IsTrue();
        await Assert.That(await CountQueuedImportsAsync(sam)).IsEqualTo(1);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    [Test]
    public async Task The_extracted_text_is_returned_by_the_read_only_while_the_import_is_drafted()
    {
        var sam = await App.CreateHouseholdAsync();
        var lines = CreateStewLines(ImportScenes.CreateUniqueWord());
        var drafted = await ImportFileAsync(sam, DocumentFixtures.CreatePdf(lines));

        var whileDrafted = await App.Send<Result<Import>>(new GetImport(sam, drafted.Id));
        await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, drafted.Id));
        var afterSaving = await App.Send<Result<Import>>(new GetImport(sam, drafted.Id));

        await Assert.That(whileDrafted.Value.Text).IsEqualTo(string.Join('\n', lines));
        await Assert.That(afterSaving.Value.Text).IsNull();
    }

    [Test]
    public async Task Saving_the_draft_records_the_file_as_the_source_with_its_name_and_no_address()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportFileAsync(sam, DocumentFixtures.CreateStewPdf());

        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));

        var provenance = (await App.Send<Result<Recipe>>(new GetRecipe(sam, saved.Value.Id)))
            .Value
            .Provenance!;
        await Assert.That(provenance.SourceUrl).IsNull();
        await Assert.That(provenance.Method).IsEqualTo(ExtractionSource.DocumentText);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.File);
        await Assert.That(provenance.FileName).IsEqualTo("stew.pdf");
        await Assert.That(provenance.ImportId).IsEqualTo(import.Id);
    }

    [Test]
    public async Task Deleting_the_recipe_removes_the_stored_file()
    {
        var sam = await App.CreateHouseholdAsync();
        var import = await ImportFileAsync(sam, DocumentFixtures.CreateStewPdf());
        var saved = await App.Send<Result<Recipe>>(CreateReviewedRecipe(sam, import.Id));
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);

        await App.Send<Result>(new DeleteRecipe(sam, saved.Value.Id));

        await Assert
            .That(
                await Eventually.Is(() =>
                    Task.FromResult(App.Blobs.CountHeldBlobs(sam.HouseholdId) == 0)
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task Another_household_cannot_read_a_file_import_or_its_text()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var import = await ImportFileAsync(sam, DocumentFixtures.CreateStewPdf());

        var alexReads = await App.Send<Result<Import>>(new GetImport(alex, import.Id));
        await App.Send(new FetchImport(alex, import.Id));
        await App.Send(new BuildImportDraft(alex, import.Id));

        await Assert.That(alexReads.HasError<NoSuchImport>()).IsTrue();
    }
}
