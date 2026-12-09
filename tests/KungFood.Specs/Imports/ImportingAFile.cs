using System.Security.Cryptography;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Models;
using KungFood.Testing;

namespace KungFood.Specs.Imports;

public class ImportingAFile
{
    private const string Stew =
        "Smoky Lentil Stew\nIngredients\n1½ cups brown lentils, rinsed\n2 tbsp olive oil\nMethod\n1. Heat the oil in a pot.\n2. Add the lentils and simmer for 25 minutes.";

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static async Task<Import> UploadedAsync(
        SpecSystem system,
        SignedUpAccount who,
        string name,
        string? text,
        ImportFailure? refused = null,
        string? fileName = "stew.pdf"
    )
    {
        if (text is not null)
            system.Fake<FakeDocumentText>().Holds(name, text);
        if (refused is { } failure)
            system.Fake<FakeDocumentText>().Refuses(name, failure);

        var started = await system.Send<Result<Import>>(
            new StartFileImport(who.Caller, fileName, FakeDocumentText.Pdf(name))
        );
        return await ImportsSystem.SettledAsync(system, who.Caller, started.Value.Id);
    }

    private static CreateRecipe Reviewed(SignedUpAccount sam, Guid importId) =>
        new(
            sam.Caller,
            "Smoky Lentil Stew",
            [
                new IngredientGroupDraft(
                    null,
                    [new IngredientLineDraft("2 tbsp olive oil", 2, 1, "tbsp", "olive oil", null)]
                ),
            ],
            [new StepGroupDraft(null, [new("Heat the oil in a pot.")])],
            importId
        );

    [Test]
    public async Task Starting_a_file_import_keeps_the_file_as_its_snapshot_and_queues_it()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var content = FakeDocumentText.Pdf("stew");

        var started = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, @"C:\Users\sam\Documents\  stew.pdf ", content)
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
        var stored = await system
            .Fake<InMemoryBlobStore>()
            .ReadAsync(sam.Caller.HouseholdId, snapshot.Blob);
        await Assert.That(stored!.Content).IsEquivalentTo(content);
        await Assert.That(stored.ContentType).IsEqualTo("application/pdf");
        await Assert.That(system.Fake<FakePageFetcher>().Requested).IsEmpty();
    }

    [Test]
    public async Task The_text_taken_from_the_file_is_read_like_pasted_text_and_the_method_is_document_text()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await UploadedAsync(system, sam, "stew", Stew);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = import.Draft!;
        await Assert.That(draft.Method).IsEqualTo(ExtractedMethod.DocumentText);
        await Assert.That(draft.Title).IsEqualTo("Smoky Lentil Stew");
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["1½ cups brown lentils, rinsed", "2 tbsp olive oil"]);
        await Assert
            .That(draft.StepGroups.Single().Steps)
            .IsEquivalentTo([
                "Heat the oil in a pot.",
                "Add the lentils and simmer for 25 minutes.",
            ]);
        await Assert.That(draft.Unsplit).IsFalse();
        await Assert.That(system.Fake<FakeModelGateway>().Asked).IsEmpty();
    }

    [Test]
    public async Task Text_with_no_headings_is_drafted_unsplit_with_nothing_lost()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        const string body = "Stir a cup of lentils into two cups of water.\nSimmer for 25 minutes.";

        var import = await UploadedAsync(system, sam, "plain", $"Smoky Lentil Stew\n{body}");

        var draft = import.Draft!;
        await Assert.That(draft.Unsplit).IsTrue();
        await Assert.That(draft.Method).IsEqualTo(ExtractedMethod.DocumentText);
        await Assert.That(draft.StepGroups.Single().Steps).IsEquivalentTo([body]);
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
        var (system, sam) = await StartAsync();
        await using var _ = system;

        system.Fake<FakeDocumentPictures>().HasPages(FakeDocumentText.Pdf("bad"), 1);

        var import = await UploadedAsync(system, sam, "bad", null, reason);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(reason);
        await Assert.That(import.Snapshot).IsNotNull();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
        await Assert
            .That(system.Fake<FakeModelGateway>().Asked.Count)
            .IsEqualTo(reason == ImportFailure.NoTextLayer ? 1 : 0);
    }

    [Test]
    public async Task Text_with_nothing_recipe_like_in_it_fails_as_nothing_readable()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var import = await UploadedAsync(system, sam, "blank", "   \n  ");

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(import.Failure).IsEqualTo(ImportFailure.NothingReadable);
    }

    [Test]
    public async Task An_empty_file_is_refused_and_nothing_is_recorded_or_stored()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var started = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, "a.pdf", [])
        );

        await Assert
            .That(started.HasError<ImportFileInvalid>(e => e.Reason == ImportFileReason.Empty))
            .IsTrue();
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(0);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_file_of_another_type_is_refused_whatever_its_name_says_and_nothing_is_stored()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var notPdf = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, "stew.pdf", "just some text"u8.ToArray())
        );
        var oldDoc = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, "stew.docx", DocumentFixtures.LegacyDoc())
        );
        var zip = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, "stew.docx", DocumentFixtures.PlainZip())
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
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(0);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_docx_is_recognised_by_its_content()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;

        var started = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, "stew", DocumentFixtures.StewDocx())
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
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var header = FakeDocumentText.Pdf("big");
        var over = new byte[ImportRules.FileMaxBytes + 1];
        var at = new byte[ImportRules.FileMaxBytes];
        header.CopyTo(over, 0);
        header.CopyTo(at, 0);

        var refused = await system.Send<Result<Import>>(
            new StartFileImport(sam.Caller, "a.pdf", over)
        );
        var taken = await system.Send<Result<Import>>(new StartFileImport(sam.Caller, "a.pdf", at));

        await Assert.That(refused.HasError<ImportFileTooLarge>()).IsTrue();
        await Assert.That(taken.IsSuccess).IsTrue();
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task The_extracted_text_is_returned_by_the_read_only_while_the_import_is_drafted()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var drafted = await UploadedAsync(system, sam, "stew", Stew);

        var whileDrafted = await system.Send<Result<Import>>(new GetImport(sam.Caller, drafted.Id));
        await system.Send<Result<Recipe>>(Reviewed(sam, drafted.Id));
        var afterSaving = await system.Send<Result<Import>>(new GetImport(sam.Caller, drafted.Id));

        await Assert.That(whileDrafted.Value.Text).IsEqualTo(Stew);
        await Assert.That(afterSaving.Value.Text).IsNull();
    }

    [Test]
    public async Task Saving_the_draft_records_the_file_as_the_source_with_its_name_and_no_address()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await UploadedAsync(system, sam, "stew", Stew);

        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));

        var provenance = (
            await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, saved.Value.Id))
        )
            .Value
            .Provenance!;
        await Assert.That(provenance.SourceUrl).IsNull();
        await Assert.That(provenance.Method).IsEqualTo(ExtractedMethod.DocumentText);
        await Assert.That(provenance.Kind).IsEqualTo(ImportSourceKind.File);
        await Assert.That(provenance.FileName).IsEqualTo("stew.pdf");
        await Assert.That(provenance.ImportId).IsEqualTo(import.Id);
    }

    [Test]
    public async Task Deleting_the_recipe_removes_the_stored_file()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var import = await UploadedAsync(system, sam, "stew", Stew);
        var saved = await system.Send<Result<Recipe>>(Reviewed(sam, import.Id));
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);

        await system.Send<Result>(new DeleteRecipe(sam.Caller, saved.Value.Id));

        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task Another_household_cannot_read_a_file_import_or_its_text()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var import = await UploadedAsync(system, sam, "stew", Stew);

        var alexReads = await system.Send<Result<Import>>(new GetImport(alex.Caller, import.Id));
        await system.Send(new FetchImport(alex.Caller, import.Id));
        await system.Send(new DraftImport(alex.Caller, import.Id));

        await Assert.That(alexReads.HasError<NoSuchImport>()).IsTrue();
    }
}
