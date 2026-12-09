using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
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

    public static async Task<OutgoingMessages> Handle(
        FetchImport command,
        IImportRepository imports,
        IPageFetcher fetcher,
        IBlobStore blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { Status: ImportStatus.Queued, SourceUrl: { } sourceUrl } import
        )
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

    public static async Task Handle(
        DraftImport command,
        IImportRepository imports,
        IRecipeRepository recipes,
        IBlobStore blobs,
        IRecipePageReader reader,
        IReadableText readable,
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
        ExtractedRecipe? recipe;
        Func<string> readableText;
        if (import.Kind == ImportSourceKind.Text)
        {
            var text = Encoding.UTF8.GetString(page.Content);
            recipe = PastedTextReader.Read(text);
            readableText = () => ReadableText.Cut(text);
        }
        else
        {
            var html = PageText.Decode(page.Content, snapshot.Charset);
            recipe = reader.Read(html, snapshot.FinalUrl!);
            readableText = () => readable.Of(html);
        }

        var draft = await ImportModelFallback.DraftAsync(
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
        UndoImport command,
        IImportRepository imports,
        IRecipeRepository recipes,
        IBlobStore blobs,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await imports.FindAsync(householdId, command.ImportId, cancellationToken)
            is not { } import
        )
            return Result.Fail<Import>(new NoSuchImport());
        if (import is not { Status: ImportStatus.Saved })
            return Result.Fail<Import>(new ImportNotSaved());

        var recipe = import.RecipeId is { } recipeId
            ? await recipes.FindAsync(householdId, recipeId, cancellationToken)
            : null;
        if (recipe is { Version: > 1 } && !command.ConfirmLosingEdits)
            return Result.Fail<Import>(new ImportHasEdits(recipe.Version - 1));

        if (recipe is not null)
            await recipes.RemoveAsync(householdId, recipe.Id, cancellationToken);
        var undoneAt = clock.GetUtcNow();
        if (
            !await imports.MarkUndoneAsync(
                householdId,
                import.Id,
                command.Caller.AccountId,
                undoneAt,
                cancellationToken
            )
        )
            return Result.Fail<Import>(new ImportNotSaved());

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
                        "The snapshot {Blob} of undone import {ImportId} was not removed.",
                        snapshot.Blob.Value,
                        import.Id
                    );
            }
        }

        return Result.Ok(
            import with
            {
                Status = ImportStatus.Undone,
                Snapshot = null,
                Draft = null,
                RecipeId = null,
                UndoneAt = undoneAt,
                UndoneBy = command.Caller.AccountId,
            }
        );
    }

    public static async Task<Result<Import>> Handle(
        GetImport query,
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

        return Result.Ok(import);
    }
}
