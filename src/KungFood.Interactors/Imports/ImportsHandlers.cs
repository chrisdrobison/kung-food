using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Interactors.Models;
using KungFood.Repositories;
using Wolverine;
using Wolverine.Attributes;

namespace KungFood.Interactors.Imports;

[WolverineHandler]
public static class ImportsHandlers
{
    public static async Task<(Result<Import>, OutgoingMessages)> Handle(
        StartImport command,
        IImportRepository imports,
        IBlobStore blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (command.Text is not null)
            return await StartTextAsync(command, imports, blobs, clock, cancellationToken);

        if (ImportRules.ParseSource(command.Url) is not { } url)
            return (Result.Fail<Import>(new ImportUrlInvalid()), []);

        var import = new Import(
            Guid.CreateVersion7(),
            url,
            ImportStatus.Queued,
            command.Caller.AccountId,
            clock.GetUtcNow(),
            null,
            null
        );
        await imports.AddAsync(command.Caller.HouseholdId, import, cancellationToken);
        return (Result.Ok(import), [new FetchImport(command.Caller, import.Id)]);
    }

    private static async Task<(Result<Import>, OutgoingMessages)> StartTextAsync(
        StartImport command,
        IImportRepository imports,
        IBlobStore blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrWhiteSpace(command.Url))
            return (Result.Fail<Import>(new ImportSourceAmbiguous()), []);
        if (ImportRules.ParseText(command.Text) is not { } text)
            return (Result.Fail<Import>(new ImportTextInvalid()), []);

        var householdId = command.Caller.HouseholdId;
        var bytes = Encoding.UTF8.GetBytes(text);
        var now = clock.GetUtcNow();
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(bytes, "text/plain; charset=utf-8"),
            cancellationToken
        );
        var import = new Import(
            Guid.CreateVersion7(),
            null,
            ImportStatus.Fetched,
            command.Caller.AccountId,
            now,
            null,
            new PageSnapshot(
                blob,
                null,
                now,
                Convert.ToHexStringLower(SHA256.HashData(bytes)),
                "text/plain",
                bytes.LongLength,
                "utf-8"
            ),
            Kind: ImportSourceKind.Text
        );
        try
        {
            await imports.AddAsync(householdId, import, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return (Result.Ok(import), [new DraftImport(command.Caller, import.Id)]);
    }

    public static async Task<(Result<Import>, OutgoingMessages)> Handle(
        StartFileImport command,
        IImportRepository imports,
        IBlobStore blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (command.Content.Length == 0)
            return (Result.Fail<Import>(new ImportFileInvalid(ImportFileReason.Empty)), []);
        if (command.Content.LongLength > ImportRules.FileMaxBytes)
            return (Result.Fail<Import>(new ImportFileTooLarge()), []);
        if (ImportFileTypes.Detect(command.Content) is not { } kind)
            return (
                Result.Fail<Import>(
                    new ImportFileInvalid(
                        ImportFileTypes.IsLegacyOffice(command.Content)
                            ? ImportFileReason.LegacyWord
                            : ImportFileReason.NotSupported
                    )
                ),
                []
            );

        var householdId = command.Caller.HouseholdId;
        var now = clock.GetUtcNow();
        var contentType = ImportFileTypes.ContentTypeOf(kind);
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(command.Content, contentType),
            cancellationToken
        );
        var import = new Import(
            Guid.CreateVersion7(),
            null,
            ImportStatus.Queued,
            command.Caller.AccountId,
            now,
            null,
            new PageSnapshot(
                blob,
                null,
                now,
                Convert.ToHexStringLower(SHA256.HashData(command.Content)),
                contentType,
                command.Content.LongLength
            ),
            Kind: ImportSourceKind.File,
            FileName: ImportFileTypes.CleanName(command.FileName, kind)
        );
        try
        {
            await imports.AddAsync(householdId, import, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return (Result.Ok(import), [new FetchImport(command.Caller, import.Id)]);
    }

    public static async Task<OutgoingMessages> Handle(
        FetchImport command,
        IImportRepository imports,
        IPageFetcher fetcher,
        IDocumentText documents,
        IDocumentPictures pictures,
        IBlobStore blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { Status: ImportStatus.Queued } import
        )
            return [];

        if (import is { Kind: ImportSourceKind.File, Snapshot: { } fileSnapshot })
            return await FetchFileAsync(
                command,
                fileSnapshot,
                imports,
                documents,
                pictures,
                blobs,
                cancellationToken
            );
        if (import.SourceUrl is not { } sourceUrl)
            return [];

        var fetched = await fetcher.FetchAsync(sourceUrl, cancellationToken);
        if (fetched.IsFailed)
        {
            await imports.MarkFailedAsync(
                householdId,
                import.Id,
                fetched.Failure.Value,
                cancellationToken
            );
            return [];
        }

        var page = fetched.Page;
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(page.Content, page.ContentType),
            cancellationToken
        );
        var snapshot = new PageSnapshot(
            blob,
            page.FinalUrl,
            clock.GetUtcNow(),
            Convert.ToHexStringLower(SHA256.HashData(page.Content)),
            page.ContentType,
            page.Content.LongLength,
            page.Charset
        );
        if (await imports.MarkFetchedAsync(householdId, import.Id, snapshot, cancellationToken))
            return [new DraftImport(command.Caller, import.Id)];

        await blobs.RemoveAsync(householdId, blob, cancellationToken);
        return [];
    }

    private static async Task<OutgoingMessages> FetchFileAsync(
        FetchImport command,
        PageSnapshot snapshot,
        IImportRepository imports,
        IDocumentText documents,
        IDocumentPictures pictures,
        IBlobStore blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var file = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The file of import {command.ImportId} is missing from the blob store."
            );
        var kind = ImportFileTypes.KindOf(snapshot.ContentType);
        var outcome = TextOf(documents, file, snapshot);
        if (
            outcome.IsFailed
            && kind is { } scanned
            && (scanned.IsPicture() || ImportScanReading.NeedsPictures(scanned, outcome.Failure))
        )
        {
            if (ImportScanReading.Check(file.Content, scanned, pictures) is { } over)
            {
                await imports.MarkFailedAsync(
                    householdId,
                    command.ImportId,
                    over,
                    cancellationToken
                );
                return [];
            }
        }
        else if (outcome.IsFailed)
        {
            await imports.MarkFailedAsync(
                householdId,
                command.ImportId,
                outcome.Failure.Value,
                cancellationToken
            );
            return [];
        }

        return await imports.MarkFetchedAsync(
            householdId,
            command.ImportId,
            snapshot,
            cancellationToken
        )
            ? [new DraftImport(command.Caller, command.ImportId)]
            : [];
    }

    private static DocumentTextOutcome TextOf(
        IDocumentText documents,
        Blob file,
        PageSnapshot snapshot
    ) =>
        ImportFileTypes.KindOf(snapshot.ContentType) is { } kind && !kind.IsPicture()
            ? documents.Read(file.Content, kind)
            : DocumentTextOutcome.Failed(ImportFailure.Unreadable);

    public static async Task Handle(
        DraftImport command,
        IImportRepository imports,
        IRecipeRepository recipes,
        IBlobStore blobs,
        IRecipePageReader reader,
        IReadableText readable,
        IDocumentText documents,
        IDocumentPictures pictures,
        IImageProcessor images,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not {
                Status: ImportStatus.Fetched or ImportStatus.Drafted,
                Snapshot: { } snapshot
            } import
        )
            return;

        var page = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The snapshot of import {command.ImportId} is missing from the blob store."
            );
        ExtractedRecipe? recipe = null;
        ImportDraft? draft = null;
        Func<string> readableText = () => "";
        if (import.Kind == ImportSourceKind.Text)
        {
            var text = Encoding.UTF8.GetString(page.Content);
            recipe = PastedTextReader.Read(text);
            readableText = () => ReadableText.Cut(text);
        }
        else if (import.Kind == ImportSourceKind.File)
        {
            var outcome = TextOf(documents, page, snapshot);
            var kind = ImportFileTypes.KindOf(snapshot.ContentType);
            if (
                outcome.IsFailed
                && kind is { } scanned
                && (
                    scanned.IsPicture() || ImportScanReading.NeedsPictures(scanned, outcome.Failure)
                )
            )
            {
                var (read, failure) = await ImportScanReading.ReadAsync(
                    command.Caller,
                    page.Content,
                    scanned,
                    pictures,
                    images,
                    models,
                    cancellationToken
                );
                if (read is null)
                {
                    await imports.MarkFailedAsync(
                        householdId,
                        command.ImportId,
                        failure!.Value,
                        cancellationToken
                    );
                    return;
                }

                draft = read;
            }
            else if (outcome.IsFailed)
            {
                await imports.MarkFailedAsync(
                    householdId,
                    command.ImportId,
                    outcome.Failure.Value,
                    cancellationToken
                );
                return;
            }
            else
            {
                var text = outcome.Text;
                recipe = PastedTextReader.Read(text) with { Method = ExtractedMethod.DocumentText };
                readableText = () => ReadableText.Cut(text);
            }
        }
        else
        {
            var html = PageText.Decode(page.Content, snapshot.Charset);
            recipe = reader.Read(html, snapshot.FinalUrl!);
            readableText = () => readable.Of(html);
        }

        draft ??= await ImportModelFallback.DraftAsync(
            command.Caller,
            recipe,
            readableText,
            snapshot.FinalUrl,
            models,
            cancellationToken
        );
        if (draft is not null)
        {
            var known = await recipes.ListFingerprintsAsync(
                householdId,
                DuplicateCheck.RecipesCompared,
                cancellationToken
            );
            draft = draft with
            {
                Duplicates = DuplicateCheck.Find(
                    draft,
                    new[] { import.SourceUrl, snapshot.FinalUrl }.OfType<Uri>(),
                    known
                ),
            };
            await imports.MarkDraftedAsync(householdId, command.ImportId, draft, cancellationToken);
        }
        else
            await imports.MarkFailedAsync(
                householdId,
                command.ImportId,
                ImportFailure.NothingReadable,
                cancellationToken
            );
    }

    public static async Task<Result<Import>> Handle(
        GetImport query,
        IImportRepository imports,
        IBlobStore blobs,
        IDocumentText documents,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, query.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail<Import>(new NoSuchImport());

        if (
            import
                is {
                    Kind: ImportSourceKind.Text,
                    Status: ImportStatus.Drafted,
                    Snapshot: { } snapshot
                }
            && await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken) is { } stored
        )
            return Result.Ok(import with { Text = Encoding.UTF8.GetString(stored.Content) });

        if (
            import
                is {
                    Kind: ImportSourceKind.File,
                    Status: ImportStatus.Drafted,
                    Snapshot: { } fileSnapshot
                }
            && await blobs.ReadAsync(householdId, fileSnapshot.Blob, cancellationToken) is { } file
            && TextOf(documents, file, fileSnapshot) is { IsFailed: false } outcome
        )
            return Result.Ok(import with { Text = outcome.Text });

        return Result.Ok(import);
    }
}
