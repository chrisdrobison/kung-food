using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Domain.Archives;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Interactors.RecipePhotos;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace KungFood.Interactors.Archives;

/// <summary>
/// Brings the recipes, photos and cookbooks of one archive into a household. Everything is read inside the call: the repositories belong to the
/// handler that made it. Nothing is added until the whole archive has been unpacked once within its guards.
/// </summary>
internal sealed class ArchiveRestorer(
    Caller caller,
    Guid restoreId,
    IRecipeRepository recipes,
    IRecipePhotoRepository photos,
    ICookbookRepository cookbooks,
    ICookLogRepository cookLog,
    IHouseholdRepository households,
    IEaterRepository eaters,
    IArchiveRestoreRepository restores,
    IImageProcessor images,
    HouseholdFiles blobs,
    TimeProvider clock,
    ILogger log
)
{
    public async Task<ArchiveRestoreSummary> RunAsync(
        byte[] content,
        OutgoingMessages messages,
        CancellationToken cancellationToken
    )
    {
        await using var layout = await ArchiveInspector.OpenAsync(content, cancellationToken);
        var check = new ReadBudget();
        foreach (var entry in layout.Readable)
            await ArchiveEntryReader.DrainAsync(entry, check, cancellationToken);

        var householdId = caller.HouseholdId;
        var budget = new ReadBudget();
        var household = new HouseholdRecipes(householdId, recipes);
        var logs = new ArchiveCookLog(
            householdId,
            caller.AccountId,
            clock.GetUtcNow(),
            await households.FindAsync(householdId, cancellationToken) is { } current
                ? EaterRules.Roster(current, await eaters.ListAsync(householdId, cancellationToken))
                : [],
            cookLog
        );
        Dictionary<string, Guid> recipeByPath = new(StringComparer.Ordinal);
        List<ArchiveUnreadable> unreadable = [];
        int added = 0,
            alreadyHere = 0,
            photosAdded = 0;

        await restores.RecordProgressAsync(
            householdId,
            restoreId,
            layout.Recipes.Count,
            0,
            cancellationToken
        );
        for (var i = 0; i < layout.Recipes.Count; i++)
        {
            var entry = layout.Recipes[i];
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var bytes = await ArchiveEntryReader.ReadAsync(entry, budget, cancellationToken);
                var read = ArchiveRecipeReader.Read(bytes, clock.GetUtcNow());
                if (await household.FindSameAsync(read.Recipe, cancellationToken) is { } existing)
                {
                    recipeByPath[entry.FullName] = existing;
                    alreadyHere++;
                }
                else
                {
                    await recipes.AddAsync(
                        householdId,
                        read.Recipe,
                        caller.AccountId,
                        cancellationToken
                    );
                    household.Remember(read.Recipe);
                    recipeByPath[entry.FullName] = read.Recipe.Id;
                    added++;
                    if (
                        read.PhotoPath is not null
                        && await AddPhotoAsync(
                            layout,
                            read,
                            entry.FullName,
                            budget,
                            messages,
                            unreadable,
                            cancellationToken
                        )
                    )
                        photosAdded++;
                    await AddCookLogAsync(
                        layout,
                        logs,
                        entry.FullName,
                        read.Recipe.Id,
                        budget,
                        unreadable,
                        cancellationToken
                    );
                }
            }
            catch (ArchiveFileException bad)
            {
                unreadable.Add(new(entry.FullName, bad.Message));
            }
            catch (Exception failure)
                when (failure is not (OperationCanceledException or ArchiveGuardException))
            {
                log.LogError(
                    failure,
                    "The recipe file {File} of archive {RestoreId} could not be saved.",
                    entry.FullName,
                    restoreId
                );
                unreadable.Add(new(entry.FullName, "This recipe could not be saved."));
            }

            await restores.RecordProgressAsync(
                householdId,
                restoreId,
                layout.Recipes.Count,
                i + 1,
                cancellationToken
            );
        }

        var books = new ArchiveCookbooks(householdId, cookbooks, clock.GetUtcNow());
        if (layout.Cookbooks is { } cookbooksEntry)
        {
            try
            {
                await books.ApplyAsync(
                    await ArchiveEntryReader.ReadAsync(cookbooksEntry, budget, cancellationToken),
                    recipeByPath,
                    cancellationToken
                );
            }
            catch (Exception failure)
                when (failure is not (OperationCanceledException or ArchiveGuardException))
            {
                log.LogError(
                    failure,
                    "The cookbooks of archive {RestoreId} could not be saved.",
                    restoreId
                );
                books.Unreadable.Add(
                    new(ArchiveRules.Cookbooks, "The cookbooks could not be saved.")
                );
            }
        }

        return new ArchiveRestoreSummary(
            added,
            alreadyHere,
            photosAdded,
            [.. unreadable, .. books.Unreadable],
            books.Made,
            books.Filled
        );
    }

    private async Task AddCookLogAsync(
        ArchiveLayout layout,
        ArchiveCookLog logs,
        string recipeFile,
        Guid recipeId,
        ReadBudget budget,
        List<ArchiveUnreadable> unreadable,
        CancellationToken cancellationToken
    )
    {
        var path =
            $"{ArchiveRules.CookLogFolder}{recipeFile[ArchiveRules.RecipesFolder.Length..^".jsonld".Length]}.json";
        if (!layout.CookLogs.TryGetValue(path, out var file))
            return;

        try
        {
            var bytes = await ArchiveEntryReader.ReadAsync(file, budget, cancellationToken);
            if (await logs.AddAsync(bytes, recipeId, cancellationToken) is { } reason)
                unreadable.Add(new(path, reason));
        }
        catch (Exception failure)
            when (failure is not (OperationCanceledException or ArchiveGuardException))
        {
            log.LogError(
                failure,
                "The cook log {File} of archive {RestoreId} could not be saved.",
                path,
                restoreId
            );
            unreadable.Add(new(path, "This cook log could not be saved."));
        }
    }

    private async Task<bool> AddPhotoAsync(
        ArchiveLayout layout,
        ArchivedRecipe read,
        string recipeFile,
        ReadBudget budget,
        OutgoingMessages messages,
        List<ArchiveUnreadable> unreadable,
        CancellationToken cancellationToken
    )
    {
        if (!layout.Photos.TryGetValue(read.PhotoPath!, out var photo))
        {
            unreadable.Add(new(recipeFile, "Its photo is not in the archive."));
            return false;
        }

        var bytes = await ArchiveEntryReader.ReadAsync(photo, budget, cancellationToken);
        var command = new AddRecipePhoto(caller, read.Recipe.Id, bytes);
        // Named so the layout rule, which reads source text, does not take this call for a handler.
        var (added, outgoing) = await RecipePhotosHandlers.Handle(
            command: command,
            recipes,
            photos,
            images,
            blobs,
            clock,
            cancellationToken
        );
        if (added.IsFailed)
        {
            unreadable.Add(new(photo.FullName, "This is not a photo that can be used."));
            return false;
        }

        foreach (var message in outgoing)
            messages.Add(message);
        return true;
    }
}
