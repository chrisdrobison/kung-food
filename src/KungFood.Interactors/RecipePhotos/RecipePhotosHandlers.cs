using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Application.Storage;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Storage;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;
using Wolverine.Runtime.Handlers;

namespace KungFood.Interactors.RecipePhotos;

[WolverineHandler]
public static class RecipePhotosHandlers
{
    private static readonly PhotoVariantFormat[] Formats =
    [
        PhotoVariantFormat.Avif,
        PhotoVariantFormat.WebP,
    ];

    // Wolverine cancels a handler after a minute by default and moves its message to the error queue,
    // which would leave a slow photo processing for good. The handler's own budget ends first and fails the photo.
    public static void Configure(HandlerChain chain)
    {
        if (chain.MessageType == typeof(MakePhotoVariants))
            chain.ExecutionTimeoutInSeconds = (int)
                (RecipePhotoRules.VariantsBudget + TimeSpan.FromMinutes(1)).TotalSeconds;
    }

    public static async Task<(Result<RecipePhoto>, OutgoingMessages)> Handle(
        AddRecipePhoto command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImageProcessor images,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        await quotas.IsReachedAsync(command.Caller.HouseholdId, cancellationToken)
            ? (Result.Fail<RecipePhoto>(new StorageQuotaReached()), [])
            : await AddAsync(command, recipes, photos, images, blobs, clock, cancellationToken);

    /// <summary>Adds the photo without asking the storage quota: an archive restore that has started runs to the end.</summary>
    internal static async Task<(Result<RecipePhoto>, OutgoingMessages)> AddAsync(
        AddRecipePhoto command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        IImageProcessor images,
        HouseholdFiles blobs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return (Result.Fail<RecipePhoto>(new NoSuchRecipe()), []);
        if (command.Content.Length == 0)
            return (Result.Fail<RecipePhoto>(new RecipePhotoInvalid(RecipePhotoReason.Empty)), []);
        if (command.Content.LongLength > RecipePhotoRules.MaxBytes)
            return (Result.Fail<RecipePhoto>(new RecipePhotoTooLarge()), []);

        var read = await images.ReadFactsAsync(
            new MemoryStream(command.Content),
            cancellationToken
        );
        if (read.IsRefused)
            return (Result.Fail<RecipePhoto>(Refusal(read.Refusal.Value)), []);

        var facts = read.Value;
        if (!RecipePhotoRules.IsAcceptedFormat(facts.Format))
            return (
                Result.Fail<RecipePhoto>(new RecipePhotoInvalid(RecipePhotoReason.Unsupported)),
                []
            );

        var original = await blobs.StoreAsync(
            householdId,
            new Blob(command.Content, RecipePhotoRules.ContentTypeOf(facts.Format)),
            BlobKind.Photo,
            cancellationToken
        );
        var photo = new RecipePhoto(
            Guid.CreateVersion7(),
            command.RecipeId,
            original,
            facts.Format,
            facts.DisplayWidth,
            facts.DisplayHeight,
            RecipePhotoState.Processing,
            command.Caller.AccountId,
            clock.GetUtcNow()
        );

        RecipePhoto? replaced;
        try
        {
            replaced = await photos.ReplaceAsync(householdId, photo, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, original, CancellationToken.None);
            throw;
        }

        OutgoingMessages messages =
        [
            new MakePhotoVariants(command.Caller, command.RecipeId, photo.Id),
        ];
        if (replaced is not null)
            messages.Add(new RemovePhotoBlobs(command.Caller, replaced.Blobs));
        return (Result.Ok(photo), messages);
    }

    public static async Task<(Result, OutgoingMessages)> Handle(
        RemoveRecipePhoto command,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, command.RecipeId, cancellationToken))
            return (Result.Fail(new NoSuchRecipe()), []);

        return
            await photos.RemoveAsync(householdId, command.RecipeId, cancellationToken)
                is { } removed
            ? (Result.Ok(), [new RemovePhotoBlobs(command.Caller, removed.Blobs)])
            : (Result.Fail(new NoSuchRecipePhoto()), []);
    }

    public static async Task<Result<Blob>> Handle(
        GetRecipePhotoImage query,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        HouseholdFiles blobs,
        CancellationToken cancellationToken
    )
    {
        var householdId = query.Caller.HouseholdId;
        if (!await recipes.ExistsAsync(householdId, query.RecipeId, cancellationToken))
            return Result.Fail<Blob>(new NoSuchRecipe());
        return await RecipePhotoImages.ReadAsync(
            householdId,
            query.RecipeId,
            query.Variant,
            photos,
            blobs,
            cancellationToken
        );
    }

    public static async Task<OutgoingMessages> Handle(
        MakePhotoVariants command,
        IRecipePhotoRepository photos,
        IImageProcessor images,
        HouseholdFiles blobs,
        ILoggerFactory logs,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var householdId = command.Caller.HouseholdId;
        if (
            await photos.FindAsync(householdId, command.RecipeId, cancellationToken)
                is not { State: RecipePhotoState.Processing } photo
            || photo.Id != command.PhotoId
        )
            return [];

        using var budget = new CancellationTokenSource(RecipePhotoRules.VariantsBudget, clock);
        using var allowed = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            budget.Token
        );
        var made = new List<BlobId>();
        try
        {
            var original = await blobs.ReadAsync(householdId, photo.Original, allowed.Token);
            if (original is null)
                return await FailAsync(RecipePhotoFailure.Unavailable);

            var preview = await images.ReadPreviewAsync(
                new MemoryStream(original.Content),
                RecipePhotoRules.PreviewEdge,
                allowed.Token
            );
            if (preview.IsRefused)
                return await FailAsync(FailureOf(preview.Refusal.Value));

            var variants = new List<PhotoVariant>();
            foreach (var edge in RecipePhotoRules.EdgesFor(Math.Max(photo.Width, photo.Height)))
            foreach (var format in Formats)
            {
                using var output = new MemoryStream();
                var written = await images.WriteVariantAsync(
                    new MemoryStream(original.Content),
                    output,
                    new ImageVariantRequest(
                        format == PhotoVariantFormat.Avif
                            ? ImageVariantFormat.Avif
                            : ImageVariantFormat.WebP,
                        edge,
                        format == PhotoVariantFormat.Avif
                            ? RecipePhotoRules.AvifQuality
                            : RecipePhotoRules.WebPQuality
                    ),
                    allowed.Token
                );
                if (written.IsRefused)
                    return await FailAsync(FailureOf(written.Refusal.Value));

                var bytes = output.ToArray();
                var id = await blobs.StoreAsync(
                    householdId,
                    new Blob(bytes, PhotoVariantName.ContentTypeOf(format)),
                    BlobKind.Photo,
                    allowed.Token
                );
                made.Add(id);
                variants.Add(
                    new PhotoVariant(
                        edge,
                        written.Value.Width,
                        written.Value.Height,
                        format,
                        id,
                        bytes.LongLength
                    )
                );
            }

            if (
                await photos.MarkReadyAsync(
                    householdId,
                    photo.Id,
                    Blurhash.Of(preview.Value),
                    variants,
                    allowed.Token
                )
            )
                return [];

            return await DropMadeAsync();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await DropMadeAsync();
            throw;
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested)
        {
            logs.CreateLogger("KungFood.RecipePhotos")
                .LogWarning(
                    "The variants of photo {PhotoId} of recipe {RecipeId} were not made within {Budget}.",
                    photo.Id,
                    photo.RecipeId,
                    RecipePhotoRules.VariantsBudget
                );
            return await FailAsync(RecipePhotoFailure.Unavailable);
        }
        catch (Exception failure)
        {
            logs.CreateLogger("KungFood.RecipePhotos")
                .LogError(
                    failure,
                    "The variants of photo {PhotoId} of recipe {RecipeId} could not be made.",
                    photo.Id,
                    photo.RecipeId
                );
            return await FailAsync(RecipePhotoFailure.Unavailable);
        }

        // Blobs made in this attempt are removed now; any the store refuses to remove go to a durable removal so none is lost.
        async Task<OutgoingMessages> DropMadeAsync()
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

        async Task<OutgoingMessages> FailAsync(RecipePhotoFailure reason)
        {
            var messages = await DropMadeAsync();
            await photos.MarkFailedAsync(householdId, photo.Id, reason, cancellationToken);
            return messages;
        }
    }

    public static async Task Handle(
        RemovePhotoBlobs command,
        HouseholdFiles blobs,
        ILoggerFactory logs
    )
    {
        Exception? failed = null;
        foreach (var id in command.Blobs)
        {
            try
            {
                await blobs.RemoveAsync(command.Caller.HouseholdId, id);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                failed = failure;
                logs.CreateLogger("KungFood.RecipePhotos")
                    .LogError(
                        failure,
                        "The blob {Blob} of a removed photo was not removed.",
                        id.Value
                    );
            }
        }

        if (failed is not null)
            throw new IOException("Some blobs of a removed photo were not removed.", failed);
    }

    private static RecipePhotoFailure FailureOf(ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.Unsupported => RecipePhotoFailure.Unsupported,
            ImageRefusal.TooLarge => RecipePhotoFailure.TooLarge,
            _ => RecipePhotoFailure.Damaged,
        };

    private static Error Refusal(ImageRefusal refusal) =>
        refusal switch
        {
            ImageRefusal.TooLarge => new RecipePhotoTooLarge(),
            ImageRefusal.Unsupported => new RecipePhotoInvalid(RecipePhotoReason.Unsupported),
            _ => new RecipePhotoInvalid(RecipePhotoReason.NotAnImage),
        };
}
