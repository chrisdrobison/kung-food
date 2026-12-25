using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Storage;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Storage;
using KungFood.Interactors.Models;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.Imports;

[WolverineHandler]
public static class ImportsHandlers
{
    /// <summary>
    /// Gives <see cref="FetchImport"/> 90 seconds instead of the usual limit, because reading a video may take 40 and its page may
    /// then still have to be fetched.
    /// </summary>
    public static void Configure(HandlerChain chain)
    {
        if (chain.MessageType == typeof(FetchImport))
            chain.ExecutionTimeoutInSeconds = 90;
    }

    public static async Task<(Result<Import>, OutgoingMessages)> Handle(
        StartImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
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
        HouseholdFiles blobs,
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
            BlobKind.Import,
            cancellationToken
        );
        var several = RecipeSplitter.FindSeveral(text).Count;
        var import = new Import(
            Guid.CreateVersion7(),
            null,
            several switch
            {
                0 => ImportStatus.Fetched,
                <= ImportRules.MaxFoundRecipes => ImportStatus.NeedsChoice,
                _ => ImportStatus.Failed,
            },
            command.Caller.AccountId,
            now,
            several > ImportRules.MaxFoundRecipes ? ImportFailure.TooManyRecipes : null,
            new ImportSnapshot(
                blob,
                null,
                now,
                Convert.ToHexStringLower(SHA256.HashData(bytes)),
                "text/plain",
                bytes.LongLength,
                "utf-8"
            ),
            Kind: ImportSourceKind.Text,
            FoundCount: several is > 0 and <= ImportRules.MaxFoundRecipes ? several : null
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
        return (
            Result.Ok(import),
            import.Status == ImportStatus.Fetched
                ? [new BuildImportDraft(command.Caller, import.Id)]
                : []
        );
    }

    public static Task<(Result<Import>, OutgoingMessages)> Handle(
        StartFileImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        StartFileAsync(
            command.Caller,
            command.FileName,
            command.Content,
            null,
            imports,
            blobs,
            quotas,
            clock,
            cancellationToken
        );

    public static async Task<(Result<Import>, OutgoingMessages)> Handle(
        StartDriveImport command,
        IDriveFileReader drive,
        IImportRepository imports,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var read = await drive.ReadAsync(
            command.AccessToken,
            command.FileId,
            PaprikaRules.FileMaxBytes,
            cancellationToken
        );
        if (read.IsFailed)
            return (
                Result.Fail<Import>(
                    read.Failure switch
                    {
                        DriveFailure.AccessExpired => new DriveAccessExpired(),
                        DriveFailure.NotFound => new DriveFileUnavailable(),
                        DriveFailure.NotSupported => new ImportFileInvalid(
                            ImportFileReason.NotSupported
                        ),
                        DriveFailure.TooLarge => new ImportFileTooLarge(),
                        _ => new DriveUnavailable(),
                    }
                ),
                []
            );

        return await StartFileAsync(
            command.Caller,
            read.File.Name,
            read.File.Content,
            command.FileId,
            imports,
            blobs,
            quotas,
            clock,
            cancellationToken
        );
    }

    private static async Task<(Result<Import>, OutgoingMessages)> StartFileAsync(
        Caller caller,
        string? fileName,
        byte[] content,
        string? driveFileId,
        IImportRepository imports,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (content.Length == 0)
            return (Result.Fail<Import>(new ImportFileInvalid(ImportFileReason.Empty)), []);
        if (content.LongLength > PaprikaRules.FileMaxBytes)
            return (Result.Fail<Import>(new ImportFileTooLarge()), []);
        var detected = ImportFileTypes.Detect(content);
        if (content.LongLength > ImportRules.FileMaxBytes && detected != ImportFileKind.Paprika)
            return (Result.Fail<Import>(new ImportFileTooLarge()), []);
        if (detected is not { } kind)
            return (
                Result.Fail<Import>(
                    new ImportFileInvalid(
                        ImportFileTypes.IsLegacyOffice(content)
                            ? ImportFileReason.LegacyWord
                            : ImportFileReason.NotSupported
                    )
                ),
                []
            );

        var householdId = caller.HouseholdId;
        if (await quotas.IsReachedAsync(householdId, cancellationToken))
            return (Result.Fail<Import>(new StorageQuotaReached()), []);

        var now = clock.GetUtcNow();
        var contentType = ImportFileTypes.GetContentType(kind);
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(content, contentType),
            BlobKind.Import,
            cancellationToken
        );
        var import = new Import(
            Guid.CreateVersion7(),
            null,
            ImportStatus.Queued,
            caller.AccountId,
            now,
            null,
            new ImportSnapshot(
                blob,
                null,
                now,
                Convert.ToHexStringLower(SHA256.HashData(content)),
                contentType,
                content.LongLength
            ),
            Kind: ImportSourceKind.File,
            FileName: ImportFileTypes.CleanName(fileName, kind),
            DriveFileId: driveFileId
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
        return (Result.Ok(import), [new FetchImport(caller, import.Id)]);
    }

    public static async Task<(Result<Import>, OutgoingMessages)> Handle(
        StartPageImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (ImportRules.ParseSource(command.Url) is not { } parsed)
            return (Result.Fail<Import>(new ImportUrlInvalid()), []);
        if (command.Html.LongLength > ImportRules.PageMaxBytes)
            return (Result.Fail<Import>(new ImportPageTooLarge()), []);
        if (string.IsNullOrWhiteSpace(Encoding.UTF8.GetString(command.Html)))
            return (Result.Fail<Import>(new ImportPageInvalid()), []);

        var address = new Uri(parsed.GetLeftPart(UriPartial.Query));
        var householdId = command.Caller.HouseholdId;
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(command.Html, "text/html; charset=utf-8"),
            BlobKind.Import,
            cancellationToken
        );
        var now = clock.GetUtcNow();
        var import = new Import(
            Guid.CreateVersion7(),
            address,
            ImportStatus.Fetched,
            command.Caller.AccountId,
            now,
            null,
            new ImportSnapshot(
                blob,
                address,
                now,
                Convert.ToHexStringLower(SHA256.HashData(command.Html)),
                "text/html",
                command.Html.LongLength,
                "utf-8"
            ),
            Kind: ImportSourceKind.Url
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
        return (Result.Ok(import), [new BuildImportDraft(command.Caller, import.Id)]);
    }

    public static async Task<OutgoingMessages> Handle(
        FetchImport command,
        IImportRepository imports,
        IPageFetcher fetcher,
        IVideoReader videos,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        HouseholdFiles blobs,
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

        if (
            import is { Kind: ImportSourceKind.File, Snapshot: { } paprikaSnapshot }
            && IsPaprika(paprikaSnapshot)
        )
            return await FetchPaprikaAsync(
                command,
                paprikaSnapshot,
                imports,
                paprika,
                blobs,
                cancellationToken
            );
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

        if (
            YouTubeAddress.FindVideoId(sourceUrl) is { } videoId
            && await videos.ReadAsync(videoId, cancellationToken) is { } video
        )
            return await KeepSnapshotAsync(
                command,
                new FetchedPage(
                    JsonSerializer.SerializeToUtf8Bytes(video),
                    YouTubeAddress.BuildWatchUrl(video.Id),
                    ImportFileTypes.VideoContentType
                ),
                imports,
                blobs,
                clock,
                cancellationToken
            );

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

        return await KeepSnapshotAsync(
            command,
            fetched.Page,
            imports,
            blobs,
            clock,
            cancellationToken
        );
    }

    /// <summary>
    /// Stores what was fetched, marks the import as fetched and returns the message that drafts it. Removes the stored copy when the
    /// import can no longer be marked.
    /// </summary>
    private static async Task<OutgoingMessages> KeepSnapshotAsync(
        FetchImport command,
        FetchedPage page,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(page.Content, page.ContentType),
            BlobKind.Import,
            cancellationToken
        );
        var snapshot = new ImportSnapshot(
            blob,
            page.FinalUrl,
            clock.GetUtcNow(),
            Convert.ToHexStringLower(SHA256.HashData(page.Content)),
            page.ContentType,
            page.Content.LongLength,
            page.Charset
        );
        if (
            await imports.MarkFetchedAsync(
                householdId,
                command.ImportId,
                snapshot,
                cancellationToken
            )
        )
            return [new BuildImportDraft(command.Caller, command.ImportId)];

        await blobs.RemoveAsync(householdId, blob, cancellationToken);
        return [];
    }

    private static bool IsPaprika(ImportSnapshot snapshot) =>
        snapshot.ContentType
            is ImportFileTypes.PaprikaContentType
                or ImportFileTypes.PaprikaEntryContentType;

    private static async Task<OutgoingMessages> FetchPaprikaAsync(
        FetchImport command,
        ImportSnapshot snapshot,
        IImportRepository imports,
        IPaprikaRecipeReader paprika,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var file = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The file of import {command.ImportId} is missing from the blob store."
            );
        var outcome = paprika.Read(file.Content, withPhotos: false);
        if (outcome.IsFailed || outcome.Recipes.Count == 0)
        {
            await imports.MarkFailedAsync(
                householdId,
                command.ImportId,
                outcome.Failure ?? ImportFailure.NothingReadable,
                cancellationToken
            );
            return [];
        }

        if (outcome is { Recipes.Count: 1, Skipped.Count: 0 })
            return await imports.MarkFetchedAsync(
                householdId,
                command.ImportId,
                snapshot,
                cancellationToken
            )
                ? [new BuildImportDraft(command.Caller, command.ImportId)]
                : [];

        await imports.MarkNeedsChoiceAsync(
            householdId,
            command.ImportId,
            snapshot,
            outcome.Recipes.Count,
            cancellationToken
        );
        return [];
    }

    private static PaprikaRecipe? ReadPaprikaRecipe(
        IPaprikaRecipeReader paprika,
        Blob blob,
        ImportSnapshot snapshot
    ) =>
        snapshot.ContentType == ImportFileTypes.PaprikaEntryContentType
            ? PaprikaRecipe.FromBytes(blob.Content)
        : paprika.Read(blob.Content, withPhotos: true) is { IsFailed: false, Recipes: [var only] }
            ? only
        : null;

    private static async Task<OutgoingMessages> FetchFileAsync(
        FetchImport command,
        ImportSnapshot snapshot,
        IImportRepository imports,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        var file = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The file of import {command.ImportId} is missing from the blob store."
            );
        var kind = ImportFileTypes.FindKind(snapshot.ContentType);
        var outcome = ReadDocumentText(documents, file, snapshot);
        if (
            outcome.IsFailed
            && kind is { } scanned
            && (scanned.IsPicture() || ImportScanReading.NeedsPictures(scanned, outcome.Failure))
        )
        {
            if (ImportScanReading.CheckPictureLimits(file.Content, scanned, pictures) is { } over)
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

        if (!outcome.IsFailed && RecipeSplitter.FindSeveral(outcome.Text) is { Count: > 1 } found)
        {
            if (found.Count > ImportRules.MaxFoundRecipes)
                await imports.MarkFailedAsync(
                    householdId,
                    command.ImportId,
                    ImportFailure.TooManyRecipes,
                    cancellationToken
                );
            else
                await imports.MarkNeedsChoiceAsync(
                    householdId,
                    command.ImportId,
                    snapshot,
                    found.Count,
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
            ? [new BuildImportDraft(command.Caller, command.ImportId)]
            : [];
    }

    private static DocumentTextOutcome ReadDocumentText(
        IDocumentTextReader documents,
        Blob file,
        ImportSnapshot snapshot
    ) =>
        snapshot.ContentType == "text/plain"
            ? DocumentTextOutcome.Read(Encoding.UTF8.GetString(file.Content))
        : ImportFileTypes.FindKind(snapshot.ContentType) is { } kind && !kind.IsPicture()
            ? documents.Read(file.Content, kind)
        : DocumentTextOutcome.Failed(ImportFailure.Unreadable);

    public static async Task<OutgoingMessages> Handle(
        BuildImportDraft command,
        IImportRepository imports,
        IRecipeRepository recipes,
        HouseholdFiles blobs,
        IRecipePageReader reader,
        IReadableTextExtractor readable,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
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
            return [];

        var page = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The snapshot of import {command.ImportId} is missing from the blob store."
            );
        ExtractedRecipe? recipe = null;
        ImportDraft? draft = null;
        Func<string> readableText = () => "";
        var paprikaPhoto = false;
        if (import.Kind == ImportSourceKind.File && IsPaprika(snapshot))
        {
            if (ReadPaprikaRecipe(paprika, page, snapshot) is not { } entry)
            {
                await imports.MarkFailedAsync(
                    householdId,
                    command.ImportId,
                    ImportFailure.Unreadable,
                    cancellationToken
                );
                return [];
            }

            paprikaPhoto = entry.Photo is not null;
            draft = ImportDraft.From(PaprikaRecipes.ToExtracted(entry));
        }
        else if (import.Kind == ImportSourceKind.Text)
        {
            (recipe, readableText) = ReadPastedText(page);
        }
        else if (import.Kind == ImportSourceKind.File)
        {
            var outcome = ReadDocumentText(documents, page, snapshot);
            var kind = ImportFileTypes.FindKind(snapshot.ContentType);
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
                    return [];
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
                return [];
            }
            else
            {
                (recipe, readableText) = ReadDocumentRecipe(outcome.Text);
            }
        }
        else
        {
            (recipe, readableText) = ReadRecipePage(page, snapshot, reader, readable);
        }

        if (!(import.Kind == ImportSourceKind.File && IsPaprika(snapshot)))
            draft ??= await ImportModelFallback.DraftAsync(
                command.Caller,
                recipe,
                readableText,
                snapshot.FinalUrl,
                models,
                cancellationToken
            );
        // A video's title is always known, so a title alone says nothing was read.
        if (
            snapshot.ContentType == ImportFileTypes.VideoContentType
            && draft is { IngredientGroups.Count: 0, StepGroups.Count: 0 }
        )
            draft = null;
        if (draft is not null)
        {
            draft = await WithDuplicatesAsync(
                householdId,
                draft,
                import,
                recipes,
                cancellationToken
            );
            var wantsImage =
                import is { Image: null }
                && (
                    (import.Kind == ImportSourceKind.Url && draft.ImageUrl is not null)
                    || paprikaPhoto
                );
            var drafted = await imports.MarkDraftedAsync(
                householdId,
                command.ImportId,
                draft,
                wantsImage,
                cancellationToken
            );
            return wantsImage && drafted
                ? [new FetchImportImage(command.Caller, command.ImportId)]
                : [];
        }

        await imports.MarkFailedAsync(
            householdId,
            command.ImportId,
            ImportFailure.NothingReadable,
            cancellationToken
        );
        return [];
    }

    public static async Task<Result> Handle(
        ReadImportWithAi command,
        IImportRepository imports,
        IRecipeRepository recipes,
        HouseholdFiles blobs,
        IRecipePageReader reader,
        IReadableTextExtractor readable,
        IDocumentTextReader documents,
        ModelCaller models,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail(new NoSuchImport());
        if (import.Status == ImportStatus.Saved)
            return Result.Fail(new ImportAlreadySaved());
        if (
            import
            is not { Status: ImportStatus.Drafted, Draft: { } current, Snapshot: { } snapshot }
        )
            return Result.Fail(new ImportHasNoDraft());
        if (current.Method is ExtractionSource.ImageRead or ExtractionSource.PaprikaFile)
            return Result.Fail(new ImportHasNoText());

        var page = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The snapshot of import {command.ImportId} is missing from the blob store."
            );
        ExtractedRecipe? recipe;
        Func<string> readableText;
        if (import.Kind == ImportSourceKind.Text)
            (recipe, readableText) = ReadPastedText(page);
        else if (import.Kind == ImportSourceKind.Url)
            (recipe, readableText) = ReadRecipePage(page, snapshot, reader, readable);
        else if (ReadDocumentText(documents, page, snapshot) is { IsFailed: false } outcome)
            (recipe, readableText) = ReadDocumentRecipe(outcome.Text);
        else
            return Result.Fail(new ImportHasNoText());

        var read = await ImportModelFallback.RereadAsync(
            command.Caller,
            recipe,
            readableText(),
            snapshot.FinalUrl,
            models,
            cancellationToken
        );
        if (read.IsFailed)
            return Result.Fail(read.Errors);

        var draft = await WithDuplicatesAsync(
            householdId,
            read.Value,
            import,
            recipes,
            cancellationToken
        );
        return await imports.MarkDraftedAsync(
            householdId,
            command.ImportId,
            draft,
            cancellationToken: cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new ImportHasNoDraft());
    }

    private static (ExtractedRecipe?, Func<string>) ReadPastedText(Blob page)
    {
        var text = Encoding.UTF8.GetString(page.Content);
        return (PastedTextReader.Read(text), () => ReadableText.Cut(text));
    }

    private static (ExtractedRecipe?, Func<string>) ReadDocumentRecipe(string text) =>
        (PastedTextReader.Read(text) with { Method = ExtractionSource.DocumentText }, () =>
            ReadableText.Cut(text)
        );

    private static (ExtractedRecipe?, Func<string>) ReadRecipePage(
        Blob page,
        ImportSnapshot snapshot,
        IRecipePageReader reader,
        IReadableTextExtractor readable
    )
    {
        if (snapshot.ContentType == ImportFileTypes.VideoContentType)
        {
            var video = JsonSerializer.Deserialize<Video>(page.Content)!;
            return (VideoReading.CreateExtractedRecipe(video), () => VideoReading.BuildText(video));
        }

        var html = PageText.Decode(page.Content, snapshot.Charset);
        return (reader.Read(html, snapshot.FinalUrl!), () => readable.ExtractText(html));
    }

    private static async Task<ImportDraft> WithDuplicatesAsync(
        Guid householdId,
        ImportDraft draft,
        Import import,
        IRecipeRepository recipes,
        CancellationToken cancellationToken
    )
    {
        var known = await recipes.ListFingerprintsAsync(
            householdId,
            DuplicateCheck.RecipesCompared,
            cancellationToken
        );
        return draft with
        {
            Duplicates = DuplicateCheck.Find(
                draft,
                new[] { import.SourceUrl, import.Snapshot?.FinalUrl }.OfType<Uri>(),
                known
            ),
        };
    }

    public static async Task<OutgoingMessages> Handle(
        FetchImportImage command,
        IImportRepository imports,
        IPageFetcher fetcher,
        IPaprikaRecipeReader paprika,
        IImageProcessor images,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not {
                Status: ImportStatus.Drafted,
                Image.State: ImportImageState.Fetching,
                Snapshot: { } snapshot
            } import
        )
            return [];

        var ofFile = import.Kind == ImportSourceKind.File && IsPaprika(snapshot);
        if (!ofFile && (snapshot.FinalUrl is null || import.Draft?.ImageUrl is null))
            return [];

        var made = new List<BlobId>();
        try
        {
            (ImportImage? Image, ImportImageFailure? Failure) kept =
                await quotas.IsReachedAsync(householdId, cancellationToken)
                    ? (null, ImportImageFailure.StorageFull)
                : ofFile
                    ? await KeepPaprikaPhotoAsync(
                        paprika,
                        snapshot,
                        images,
                        blobs,
                        householdId,
                        made,
                        cancellationToken
                    )
                : await CopyImageAsync(
                    import.Draft!.ImageUrl!,
                    snapshot.FinalUrl!,
                    fetcher,
                    images,
                    blobs,
                    householdId,
                    made,
                    cancellationToken
                );
            var recorded = kept.Failure is { } failure
                ? await imports.MarkImageFailedAsync(
                    householdId,
                    command.ImportId,
                    failure,
                    cancellationToken
                )
                : await imports.MarkImageKeptAsync(
                    householdId,
                    command.ImportId,
                    kept.Image!,
                    cancellationToken
                );
            return recorded ? [] : await RemoveMadeBlobsAsync();
        }
        catch (OperationCanceledException)
        {
            await RemoveMadeBlobsAsync();
            throw;
        }
        catch (Exception failure)
        {
            logs.CreateLogger("KungFood.Imports")
                .LogError(
                    failure,
                    "The photo of import {ImportId} could not be copied.",
                    command.ImportId
                );
            var messages = await RemoveMadeBlobsAsync();
            await imports.MarkImageFailedAsync(
                householdId,
                command.ImportId,
                ImportImageFailure.Unavailable,
                CancellationToken.None
            );
            return messages;
        }

        /// <summary>Removes this attempt's blobs; those the store refuses go to a durable removal.</summary>
        async Task<OutgoingMessages> RemoveMadeBlobsAsync()
        {
            var left = new List<BlobId>();
            foreach (var id in made)
            {
                try
                {
                    await blobs.RemoveAsync(householdId, id, CancellationToken.None);
                }
                catch (Exception)
                {
                    left.Add(id);
                }
            }

            made.Clear();
            return left.Count == 0 ? [] : [new RemovePhotoBlobs(command.Caller, left)];
        }
    }

    private static async Task<(ImportImage? Image, ImportImageFailure? Failure)> CopyImageAsync(
        string imageUrl,
        Uri pageUrl,
        IPageFetcher fetcher,
        IImageProcessor images,
        HouseholdFiles blobs,
        Guid householdId,
        List<BlobId> made,
        CancellationToken cancellationToken
    )
    {
        if (ImportImageRules.ResolveAddress(imageUrl, pageUrl) is not { } address)
            return (null, ImportImageFailure.NotAnAddress);

        var fetched = await fetcher.FetchImageAsync(address, cancellationToken);
        if (fetched.IsFailed)
            return (null, ImportImageRules.ToImageFailure(fetched.Failure.Value));

        return await KeepImageAsync(
            fetched.Image.Content,
            ImportImageRules.MinEdge,
            images,
            blobs,
            householdId,
            made,
            cancellationToken
        );
    }

    private static async Task<(
        ImportImage? Image,
        ImportImageFailure? Failure
    )> KeepPaprikaPhotoAsync(
        IPaprikaRecipeReader paprika,
        ImportSnapshot snapshot,
        IImageProcessor images,
        HouseholdFiles blobs,
        Guid householdId,
        List<BlobId> made,
        CancellationToken cancellationToken
    )
    {
        var file = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException(
                "The file of the import is missing from the blob store."
            );
        if (ReadPaprikaRecipe(paprika, file, snapshot)?.Photo is not { } photo)
            return (null, ImportImageFailure.NotAnImage);
        if (photo.LongLength > RecipePhotoRules.MaxBytes)
            return (null, ImportImageFailure.TooLarge);

        return await KeepImageAsync(photo, 0, images, blobs, householdId, made, cancellationToken);
    }

    private static async Task<(ImportImage? Image, ImportImageFailure? Failure)> KeepImageAsync(
        byte[] content,
        int minEdge,
        IImageProcessor images,
        HouseholdFiles blobs,
        Guid householdId,
        List<BlobId> made,
        CancellationToken cancellationToken
    )
    {
        var read = images.ReadFacts(content);
        if (read.IsRefused)
            return (null, ToImportImageFailure(read.Refusal.Value));

        var facts = read.Value;
        if (!RecipePhotoRules.IsAcceptedFormat(facts.Format))
            return (null, ImportImageFailure.Unsupported);
        if (Math.Max(facts.DisplayWidth, facts.DisplayHeight) < minEdge)
            return (null, ImportImageFailure.TooSmall);

        var written = await images.WriteVariantsAsync(
            content,
            [
                new ImageVariantRequest(
                    ImageVariantFormat.WebP,
                    ImportImageRules.PreviewEdge,
                    ImportImageRules.PreviewQuality
                ),
            ],
            cancellationToken
        );
        if (written.IsRefused)
            return (null, ToImportImageFailure(written.Refusal.Value));

        var original = await blobs.StoreAsync(
            householdId,
            new Blob(content, RecipePhotoRules.GetContentType(facts.Format)),
            BlobKind.Import,
            cancellationToken
        );
        made.Add(original);
        var small = await blobs.StoreAsync(
            householdId,
            new Blob(written.Value[0].Content, ImportImageRules.PreviewContentType),
            BlobKind.Import,
            cancellationToken
        );
        made.Add(small);
        return (
            ImportImage.Kept(
                original,
                small,
                facts.Format,
                facts.DisplayWidth,
                facts.DisplayHeight
            ),
            null
        );
    }

    private static ImportImageFailure ToImportImageFailure(ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.Unsupported => ImportImageFailure.Unsupported,
            ImageRefusal.TooLarge => ImportImageFailure.TooLarge,
            _ => ImportImageFailure.NotAnImage,
        };

    public static async Task<Result<Blob>> Handle(
        GetImportImage query,
        IImportRepository imports,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, query.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail<Blob>(new NoSuchImport());

        return
            import.Image is { State: ImportImageState.Kept, Preview: { } preview }
            && await blobs.ReadAsync(householdId, preview, cancellationToken) is { } blob
            ? Result.Ok(blob)
            : Result.Fail<Blob>(new NoSuchImportImage());
    }

    public static async Task<Result<Blob>> Handle(
        GetImportSourcePicture query,
        IImportRepository imports,
        HouseholdFiles blobs,
        IDocumentPictureReader pictures,
        IImageProcessor images,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, query.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail<Blob>(new NoSuchImport());

        var sources = await ImportSourcePictures.ListAsync(
            householdId,
            import,
            blobs,
            pictures,
            cancellationToken
        );
        return
            query.Index >= 0
            && query.Index < sources.Count
            && await sources[query.Index]() is { } original
            && await ImportScanReading.RenderUprightJpegAsync(original, images, cancellationToken)
                is { } jpeg
            ? Result.Ok(new Blob(jpeg, ImportFileTypes.JpegContentType))
            : Result.Fail<Blob>(new NoSuchImportSourcePicture());
    }

    public static async Task<Result<Import>> Handle(
        GetImport query,
        IImportRepository imports,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, query.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail<Import>(new NoSuchImport());

        if (import.Draft?.Method == ExtractionSource.ImageRead)
        {
            var sources = await ImportSourcePictures.ListAsync(
                householdId,
                import,
                blobs,
                pictures,
                cancellationToken
            );
            return Result.Ok(import with { SourcePictures = sources.Count });
        }

        if (
            import
                is {
                    Kind: ImportSourceKind.File,
                    Status: ImportStatus.Drafted,
                    Snapshot: { } entrySnapshot
                }
            && IsPaprika(entrySnapshot)
            && await blobs.ReadAsync(householdId, entrySnapshot.Blob, cancellationToken)
                is { } entryFile
            && ReadPaprikaRecipe(paprika, entryFile, entrySnapshot) is { } entry
        )
            return Result.Ok(import with { Text = entry.BuildReadableText() });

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
            && ReadDocumentText(documents, file, fileSnapshot) is { IsFailed: false } outcome
        )
            return Result.Ok(import with { Text = outcome.Text });

        if (import is { Status: ImportStatus.NeedsChoice, Snapshot: { } waiting })
        {
            var children = await imports.ListChildrenAsync(
                householdId,
                import.Id,
                cancellationToken
            );
            var (found, skipped) = await FindRecipesInSnapshotAsync(
                householdId,
                waiting,
                blobs,
                documents,
                paprika,
                withPhotos: false,
                cancellationToken
            );
            return Result.Ok(
                import with
                {
                    Found = found,
                    Skipped = skipped,
                    Children = [.. children.Where(IsStillChosen)],
                }
            );
        }

        return Result.Ok(import);
    }

    private static readonly TimeSpan AwaitPoll = TimeSpan.FromMilliseconds(500);

    public static async Task<Result<Import>> Handle(
        AwaitImport query,
        IImportRepository imports,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        IDocumentPictureReader pictures,
        IPaprikaRecipeReader paprika,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var started = clock.GetTimestamp();
        while (
            await imports.FindAsync(query.Caller.HouseholdId, query.ImportId, cancellationToken)
                is { Status: ImportStatus.Queued or ImportStatus.Fetched }
            && query.MaxWait - clock.GetElapsedTime(started) is var left
            && left > TimeSpan.Zero
        )
            await Task.Delay(left < AwaitPoll ? left : AwaitPoll, clock, cancellationToken);

        return await Handle(
            new GetImport(query.Caller, query.ImportId),
            imports,
            blobs,
            documents,
            pictures,
            paprika,
            cancellationToken
        );
    }

    private static bool IsStillChosen(Import child) =>
        child.Status is not (ImportStatus.Discarded or ImportStatus.RecipeDeleted);

    private static async Task<(
        IReadOnlyList<FoundRecipe>? Found,
        IReadOnlyList<SkippedEntry>? Skipped
    )> FindRecipesInSnapshotAsync(
        Guid householdId,
        ImportSnapshot snapshot,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        IPaprikaRecipeReader paprika,
        bool withPhotos,
        CancellationToken cancellationToken
    )
    {
        if (await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken) is not { } stored)
            return (null, null);
        if (IsPaprika(snapshot))
            return paprika.Read(stored.Content, withPhotos) is { IsFailed: false } outcome
                ? ([.. outcome.Recipes.Select(PaprikaRecipes.ToFoundRecipe)], outcome.Skipped)
                : (null, null);

        return (
            ReadDocumentText(documents, stored, snapshot) is { IsFailed: false } read
                ? RecipeSplitter.FindSeveral(read.Text)
                : null,
            null
        );
    }

    public static async Task<(Result<IReadOnlyList<Import>>, OutgoingMessages)> Handle(
        ChooseRecipes command,
        IImportRepository imports,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        IPaprikaRecipeReader paprika,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { } parent
        )
            return (Result.Fail<IReadOnlyList<Import>>(new NoSuchImport()), []);
        if (parent is not { Status: ImportStatus.NeedsChoice, Snapshot: { } snapshot })
            return (Result.Fail<IReadOnlyList<Import>>(new ImportHasNoChoice()), []);
        if (
            command.Whole
                ? command.Indexes.Count != 0 || IsPaprika(snapshot)
                : command.Indexes.Count == 0
                    || command.Indexes.Distinct().Count() != command.Indexes.Count
        )
            return (Result.Fail<IReadOnlyList<Import>>(new ImportChoiceInvalid()), []);

        var (read, _) = await FindRecipesInSnapshotAsync(
            householdId,
            snapshot,
            blobs,
            documents,
            paprika,
            withPhotos: true,
            cancellationToken
        );
        var found = read
            ?? throw new InvalidOperationException(
                $"The text of import {parent.Id} could not be read again."
            );
        if (!command.Whole && command.Indexes.Any(index => index < 0 || index >= found.Count))
            return (Result.Fail<IReadOnlyList<Import>>(new ImportChoiceInvalid()), []);

        var wanted = command.Whole
            ?
            [
                await BuildWholeRecipeAsync(
                    parent,
                    householdId,
                    snapshot,
                    blobs,
                    documents,
                    cancellationToken
                ),
            ]
            : command.Indexes.Select(index => found[index]).ToList();

        var existing = (await imports.ListChildrenAsync(householdId, parent.Id, cancellationToken))
            .Where(IsStillChosen)
            .ToDictionary(child => child.PartIndex!.Value);
        var answered = new List<Import>();
        var messages = new OutgoingMessages();
        foreach (var recipe in wanted)
        {
            if (existing.TryGetValue(recipe.Index, out var child))
            {
                if (child.Status == ImportStatus.Fetched)
                    messages.Add(new BuildImportDraft(command.Caller, child.Id));
            }
            else
            {
                child = await AddChildAsync(
                    command.Caller,
                    parent,
                    recipe,
                    imports,
                    blobs,
                    clock,
                    cancellationToken
                );
                messages.Add(new BuildImportDraft(command.Caller, child.Id));
            }
            answered.Add(child);
        }
        return (Result.Ok<IReadOnlyList<Import>>(answered), messages);
    }

    private static async Task<FoundRecipe> BuildWholeRecipeAsync(
        Import parent,
        Guid householdId,
        ImportSnapshot snapshot,
        HouseholdFiles blobs,
        IDocumentTextReader documents,
        CancellationToken cancellationToken
    )
    {
        var stored = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException($"The text of import {parent.Id} is gone.");
        var text = ReadDocumentText(documents, stored, snapshot).Text ?? "";
        const string suffix = ", as one recipe";
        var name = parent.DisplayName;
        var room = ImportRules.FileNameMaxLength - suffix.Length;
        var title = (name.Length > room ? name[..room] : name) + suffix;
        return new FoundRecipe(ImportRules.WholeIndex, title, 0, 0, [], text);
    }

    private static async Task<Import> AddChildAsync(
        Caller caller,
        Import parent,
        FoundRecipe recipe,
        IImportRepository imports,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = caller.HouseholdId;
        var bytes = Encoding.UTF8.GetBytes(recipe.Text);
        var now = clock.GetUtcNow();
        var ofPaprika = parent.Snapshot is { } held && IsPaprika(held);
        var contentType = ofPaprika ? ImportFileTypes.PaprikaEntryContentType : "text/plain";
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(bytes, $"{contentType}; charset=utf-8"),
            BlobKind.Import,
            cancellationToken
        );
        var child = new Import(
            Guid.CreateVersion7(),
            null,
            ImportStatus.Fetched,
            caller.AccountId,
            now,
            null,
            new ImportSnapshot(
                blob,
                ofPaprika && PaprikaRecipe.FromBytes(bytes) is { } entry
                    ? PaprikaRecipes.ParseSourceUrl(entry)
                    : null,
                now,
                Convert.ToHexStringLower(SHA256.HashData(bytes)),
                contentType,
                bytes.LongLength,
                "utf-8"
            ),
            Kind: parent.Kind,
            FileName: parent.FileName,
            DriveFileId: parent.DriveFileId,
            ParentId: parent.Id,
            PartIndex: recipe.Index,
            PartTitle: recipe.Title
        );
        try
        {
            await imports.AddAsync(householdId, child, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return child;
    }

    public static Task<IReadOnlyList<Import>> Handle(
        ListImports query,
        IImportRepository imports,
        CancellationToken cancellationToken
    ) =>
        imports.ListOpenAsync(
            query.Caller.HouseholdId,
            ImportRules.QueueMaxItems,
            cancellationToken
        );

    public static async Task<(Result, OutgoingMessages)> Handle(
        DiscardImport command,
        IImportRepository imports,
        HouseholdFiles blobs,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { } import
        )
            return (Result.Fail(new NoSuchImport()), []);
        if (import.Status == ImportStatus.Saved)
            return (Result.Fail(new ImportAlreadySaved()), []);
        if (
            import.Status
                is not (ImportStatus.NeedsChoice or ImportStatus.Drafted or ImportStatus.Failed)
            || !await imports.MarkDiscardedAsync(householdId, import.Id, cancellationToken)
        )
            return (Result.Fail(new ImportNotDiscardable()), []);

        var image = await imports.TakeImageAsync(householdId, import.Id, cancellationToken);
        if (import.Snapshot is { } snapshot)
        {
            try
            {
                await blobs.RemoveAsync(householdId, snapshot.Blob, cancellationToken);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                logs.CreateLogger("KungFood.Imports")
                    .LogError(
                        failure,
                        "The snapshot {Blob} of import {ImportId} was not removed after it was discarded.",
                        snapshot.Blob.Value,
                        import.Id
                    );
            }
        }

        return (
            Result.Ok(),
            image is { Blobs.Count: > 0 } ? [new RemovePhotoBlobs(command.Caller, image.Blobs)] : []
        );
    }
}
