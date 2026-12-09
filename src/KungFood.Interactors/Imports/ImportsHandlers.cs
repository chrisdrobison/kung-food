using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.RecipePhotos;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Interactors.Models;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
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
        return (
            Result.Ok(import),
            import.Status == ImportStatus.Fetched
                ? [new DraftImport(command.Caller, import.Id)]
                : []
        );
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
        snapshot.ContentType == "text/plain"
            ? DocumentTextOutcome.Read(Encoding.UTF8.GetString(file.Content))
        : ImportFileTypes.KindOf(snapshot.ContentType) is { } kind && !kind.IsPicture()
            ? documents.Read(file.Content, kind)
        : DocumentTextOutcome.Failed(ImportFailure.Unreadable);

    public static async Task<OutgoingMessages> Handle(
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
            return [];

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
            return
                import is { Kind: ImportSourceKind.Url, Image: null }
                && draft.ImageUrl is not null
                && await imports.MarkImageFetchingAsync(
                    householdId,
                    command.ImportId,
                    cancellationToken
                )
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

    public static async Task<OutgoingMessages> Handle(
        FetchImportImage command,
        IImportRepository imports,
        IPageFetcher fetcher,
        IImageProcessor images,
        IBlobStore blobs,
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
                Snapshot.FinalUrl: { } pageUrl,
                Draft.ImageUrl: { } imageUrl
            }
        )
            return [];

        var made = new List<BlobId>();
        try
        {
            var kept = await CopyImageAsync(
                imageUrl,
                pageUrl,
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
            return recorded ? [] : await DropAsync();
        }
        catch (OperationCanceledException)
        {
            await DropAsync();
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
            var messages = await DropAsync();
            await imports.MarkImageFailedAsync(
                householdId,
                command.ImportId,
                ImportImageFailure.Unavailable,
                CancellationToken.None
            );
            return messages;
        }

        // Blobs made in this attempt are removed now; any the store refuses to remove go to a durable removal so none is lost.
        async Task<OutgoingMessages> DropAsync()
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
        IBlobStore blobs,
        Guid householdId,
        List<BlobId> made,
        CancellationToken cancellationToken
    )
    {
        if (ImportImageRules.AddressOf(imageUrl, pageUrl) is not { } address)
            return (null, ImportImageFailure.NotAnAddress);

        var fetched = await fetcher.FetchImageAsync(address, cancellationToken);
        if (fetched.IsFailed)
            return (null, ImportImageRules.FailureOf(fetched.Failure.Value));

        var content = fetched.Image.Content;
        var read = await images.ReadFactsAsync(new MemoryStream(content), cancellationToken);
        if (read.IsRefused)
            return (null, ImageFailureOf(read.Refusal.Value));

        var facts = read.Value;
        if (!RecipePhotoRules.IsAcceptedFormat(facts.Format))
            return (null, ImportImageFailure.Unsupported);
        if (Math.Max(facts.DisplayWidth, facts.DisplayHeight) < ImportImageRules.MinEdge)
            return (null, ImportImageFailure.TooSmall);

        using var preview = new MemoryStream();
        var written = await images.WriteVariantAsync(
            new MemoryStream(content),
            preview,
            new ImageVariantRequest(
                ImageVariantFormat.WebP,
                ImportImageRules.PreviewEdge,
                ImportImageRules.PreviewQuality
            ),
            cancellationToken
        );
        if (written.IsRefused)
            return (null, ImageFailureOf(written.Refusal.Value));

        var original = await blobs.StoreAsync(
            householdId,
            new Blob(content, RecipePhotoRules.ContentTypeOf(facts.Format)),
            cancellationToken
        );
        made.Add(original);
        var small = await blobs.StoreAsync(
            householdId,
            new Blob(preview.ToArray(), ImportImageRules.PreviewContentType),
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

    private static ImportImageFailure ImageFailureOf(ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.Unsupported => ImportImageFailure.Unsupported,
            ImageRefusal.TooLarge => ImportImageFailure.TooLarge,
            _ => ImportImageFailure.NotAnImage,
        };

    public static async Task<Result<Blob>> Handle(
        GetImportImage query,
        IImportRepository imports,
        IBlobStore blobs,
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

        if (import is { Status: ImportStatus.NeedsChoice, Snapshot: { } waiting })
        {
            var children = await imports.ListChildrenAsync(
                householdId,
                import.Id,
                cancellationToken
            );
            return Result.Ok(
                import with
                {
                    Found = await FoundAsync(
                        householdId,
                        waiting,
                        blobs,
                        documents,
                        cancellationToken
                    ),
                    Children = [.. children.Where(Chosen)],
                }
            );
        }

        return Result.Ok(import);
    }

    private static bool Chosen(Import child) =>
        child.Status is not (ImportStatus.Discarded or ImportStatus.RecipeDeleted);

    private static async Task<IReadOnlyList<FoundRecipe>?> FoundAsync(
        Guid householdId,
        PageSnapshot snapshot,
        IBlobStore blobs,
        IDocumentText documents,
        CancellationToken cancellationToken
    ) =>
        await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken) is { } stored
        && TextOf(documents, stored, snapshot) is { IsFailed: false } outcome
            ? RecipeSplitter.FindSeveral(outcome.Text)
            : null;

    public static async Task<(Result<IReadOnlyList<Import>>, OutgoingMessages)> Handle(
        ChooseRecipes command,
        IImportRepository imports,
        IBlobStore blobs,
        IDocumentText documents,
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
                ? command.Indexes.Count != 0
                : command.Indexes.Count == 0
                    || command.Indexes.Distinct().Count() != command.Indexes.Count
        )
            return (Result.Fail<IReadOnlyList<Import>>(new ImportChoiceInvalid()), []);

        var found = await FoundAsync(householdId, snapshot, blobs, documents, cancellationToken)
            ?? throw new InvalidOperationException(
                $"The text of import {parent.Id} could not be read again."
            );
        if (!command.Whole && command.Indexes.Any(index => index < 0 || index >= found.Count))
            return (Result.Fail<IReadOnlyList<Import>>(new ImportChoiceInvalid()), []);

        var wanted = command.Whole
            ? [await WholeAsync(parent, householdId, snapshot, blobs, documents, cancellationToken)]
            : command.Indexes.Select(index => found[index]).ToList();

        var existing = (await imports.ListChildrenAsync(householdId, parent.Id, cancellationToken))
            .Where(Chosen)
            .ToDictionary(child => child.PartIndex!.Value);
        var answered = new List<Import>();
        var messages = new OutgoingMessages();
        foreach (var recipe in wanted)
        {
            if (existing.TryGetValue(recipe.Index, out var child))
            {
                if (child.Status == ImportStatus.Fetched)
                    messages.Add(new DraftImport(command.Caller, child.Id));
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
                messages.Add(new DraftImport(command.Caller, child.Id));
            }
            answered.Add(child);
        }
        return (Result.Ok<IReadOnlyList<Import>>(answered), messages);
    }

    private static async Task<FoundRecipe> WholeAsync(
        Import parent,
        Guid householdId,
        PageSnapshot snapshot,
        IBlobStore blobs,
        IDocumentText documents,
        CancellationToken cancellationToken
    )
    {
        var stored = await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken)
            ?? throw new InvalidOperationException($"The text of import {parent.Id} is gone.");
        var text = TextOf(documents, stored, snapshot).Text ?? "";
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
        IBlobStore blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = caller.HouseholdId;
        var bytes = Encoding.UTF8.GetBytes(recipe.Text);
        var now = clock.GetUtcNow();
        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(bytes, "text/plain; charset=utf-8"),
            cancellationToken
        );
        var child = new Import(
            Guid.CreateVersion7(),
            null,
            ImportStatus.Fetched,
            caller.AccountId,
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
            Kind: parent.Kind,
            FileName: parent.FileName,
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
        IBlobStore blobs,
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
