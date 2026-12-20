using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Storage;
using KungFood.Domain.Archives;
using KungFood.Domain.Blobs;
using KungFood.Domain.Storage;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;
using Wolverine.Attributes;

namespace KungFood.Interactors.Archives;

[WolverineHandler]
public static class ArchivesHandlers
{
    public static async Task<(Result<ArchiveRestore>, OutgoingMessages)> Handle(
        StartArchiveRestore command,
        IArchiveRestoreRepository restores,
        HouseholdFiles blobs,
        StorageQuotas quotas,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await using var _ = await ArchiveInspector.OpenAsync(
                command.Content,
                cancellationToken
            );
        }
        catch (ArchiveGuardException refused)
        {
            return (Result.Fail<ArchiveRestore>(new ArchiveRefused(refused.Problem)), []);
        }

        var householdId = command.Caller.HouseholdId;
        if (!await quotas.FitsAsync(householdId, command.Content.LongLength, cancellationToken))
            return (Result.Fail<ArchiveRestore>(new StorageQuotaReached()), []);

        var blob = await blobs.StoreAsync(
            householdId,
            new Blob(command.Content, "application/zip"),
            BlobKind.Archive,
            cancellationToken
        );
        var restore = new ArchiveRestore(
            Guid.CreateVersion7(),
            command.Caller.AccountId,
            clock.GetUtcNow(),
            ArchiveRules.CleanFileName(command.FileName),
            command.Content.LongLength,
            ArchiveRestoreStatus.Queued,
            blob
        );
        try
        {
            await restores.AddAsync(householdId, restore, cancellationToken);
        }
        catch
        {
            await blobs.RemoveAsync(householdId, blob, CancellationToken.None);
            throw;
        }
        return (Result.Ok(restore), [new RunArchiveRestore(command.Caller, restore.Id)]);
    }

    public static async Task<OutgoingMessages> Handle(
        RunArchiveRestore command,
        IArchiveRestoreRepository restores,
        IRecipeRepository recipes,
        IRecipePhotoRepository photos,
        ICookbookRepository cookbooks,
        ICookLogRepository cookLog,
        IHouseholdRepository households,
        IEaterRepository eaters,
        IImageProcessor images,
        HouseholdFiles blobs,
        TimeProvider clock,
        ILoggerFactory logs,
        CancellationToken cancellationToken
    )
    {
        OutgoingMessages messages = [];
        var householdId = command.Caller.HouseholdId;
        if (
            await restores.FindAsync(householdId, command.RestoreId, cancellationToken)
                is not {
                    Status: ArchiveRestoreStatus.Queued or ArchiveRestoreStatus.Running
                } restore
            || !await restores.MarkRunningAsync(householdId, restore.Id, cancellationToken)
        )
            return messages;

        var log = logs.CreateLogger("KungFood.Archives");
        ArchiveRestoreSummary? summary = null;
        var failure = ArchiveProblem.Unexpected;
        try
        {
            if (
                restore.Blob is { } held
                && await blobs.ReadAsync(householdId, held, cancellationToken) is { } upload
            )
                summary = await new ArchiveRestorer(
                    command.Caller,
                    restore.Id,
                    recipes,
                    photos,
                    cookbooks,
                    cookLog,
                    households,
                    eaters,
                    restores,
                    images,
                    blobs,
                    clock,
                    log
                ).RunAsync(upload.Content, messages, cancellationToken);
        }
        catch (ArchiveGuardException refused)
        {
            failure = refused.Problem;
        }
        catch (Exception broken) when (broken is not OperationCanceledException)
        {
            log.LogError(broken, "Archive {RestoreId} could not be brought in.", restore.Id);
        }

        var at = clock.GetUtcNow();
        if (summary is not null)
            await restores.MarkDoneAsync(householdId, restore.Id, summary, at, cancellationToken);
        else
            await restores.MarkFailedAsync(householdId, restore.Id, failure, at, cancellationToken);

        if (restore.Blob is { } kept)
        {
            try
            {
                await blobs.RemoveAsync(householdId, kept, cancellationToken);
            }
            catch (Exception stuck) when (stuck is not OperationCanceledException)
            {
                log.LogError(
                    stuck,
                    "The upload {Blob} of archive {RestoreId} was not removed.",
                    kept.Value,
                    restore.Id
                );
            }
        }
        return messages;
    }

    public static async Task<Result<ArchiveRestore>> Handle(
        GetArchiveRestore query,
        IArchiveRestoreRepository restores,
        CancellationToken cancellationToken
    ) =>
        await restores.FindAsync(query.Caller.HouseholdId, query.RestoreId, cancellationToken)
            is { } restore
            ? Result.Ok(restore)
            : Result.Fail<ArchiveRestore>(new NoSuchArchiveRestore());

    public static async Task<IReadOnlyList<ArchiveRestore>> Handle(
        ListArchiveRestores query,
        IArchiveRestoreRepository restores,
        CancellationToken cancellationToken
    ) =>
        await restores.ListAsync(
            query.Caller.HouseholdId,
            ArchiveRules.ListLimit,
            cancellationToken
        );
}
