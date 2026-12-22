using System.Runtime.CompilerServices;
using KungFood.Application.Export;
using KungFood.Interactors.Storage;
using KungFood.Repositories;

namespace KungFood.Interactors.Export;

/// <summary>
/// The entries of a household's archive, one recipe at a time: nothing is read until the entry before has been taken, so memory holds one recipe and at most one photo.
/// The household's recipe list, photo records and cookbook list are read when enumeration starts.
/// </summary>
internal sealed class HouseholdArchiveEntries(
    Guid householdId,
    string householdName,
    DateTimeOffset exportedAt,
    IRecipeRepository recipes,
    IRecipePhotoRepository photos,
    ICookbookRepository cookbooks,
    ICookLogRepository cookLog,
    IAccountRepository accounts,
    HouseholdFiles blobs
)
{
    public async IAsyncEnumerable<ArchiveEntry> ReadAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        var counts = new ArchiveCounts();
        var names = new ExportNames();
        var written = new Dictionary<Guid, (string Title, string Path)>();
        var savers = new Dictionary<Guid, string?>();

        yield return ArchiveEntry.FromBytes("README.txt", exportedAt, ArchiveReadme.GetBytes());

        var listed = await recipes.ListAsync(householdId, cancellationToken: cancellationToken);
        var photoOf = (await photos.ListAsync(householdId, cancellationToken)).ToDictionary(p =>
            p.RecipeId
        );

        foreach (var listing in listed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (
                await recipes.FindAsync(householdId, listing.Id, cancellationToken)
                is not { } recipe
            )
                continue;

            var name = names.ClaimFileName(recipe.Id, recipe.Title);
            var path = $"recipes/{name}.jsonld";
            ArchivedPhoto? photo = null;
            if (photoOf.TryGetValue(recipe.Id, out var photoRecord))
            {
                photo = await ArchivedPhoto.ReadAsync(
                    blobs,
                    householdId,
                    photoRecord,
                    cancellationToken
                );
                if (photo is null)
                    counts.PhotosSkipped++;
            }
            var photoPath = photo is null ? null : $"photos/{name}.{photo.Extension}";

            counts.Recipes++;
            written[recipe.Id] = (recipe.Title, path);
            yield return ArchiveEntry.FromBytes(
                path,
                recipe.UpdatedAt,
                RecipeJsonLd.Write(recipe, photoPath is null ? null : $"../{photoPath}")
            );

            var saves = await recipes.ListSavesAsync(householdId, recipe.Id, cancellationToken);
            foreach (var save in saves.OrderBy(s => s.Version))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (
                    await recipes.FindVersionAsync(
                        householdId,
                        recipe.Id,
                        save.Version,
                        cancellationToken
                    )
                    is not { } kept
                )
                    continue;

                if (!savers.TryGetValue(save.SavedBy, out var saver))
                    savers[save.SavedBy] = saver = (
                        await accounts.FindAsync(save.SavedBy, cancellationToken)
                    )?.DisplayName;

                counts.Versions++;
                yield return ArchiveEntry.FromBytes(
                    $"versions/{name}/{save.Version}.json",
                    save.SavedAt,
                    RecipeVersionJson.Write(save, saver, kept)
                );
            }

            var log = await cookLog.ListAsync(householdId, recipe.Id, cancellationToken);
            if (log.Count > 0)
            {
                counts.CookLogEntries += log.Count;
                yield return ArchiveEntry.FromBytes(
                    $"cooklog/{name}.json",
                    exportedAt,
                    CookLogJson.Write(log)
                );
            }

            if (photo is not null && photoPath is not null)
            {
                counts.Photos++;
                yield return ArchiveEntry.FromBytes(
                    photoPath,
                    photoRecord!.AddedAt,
                    photo.Content,
                    compress: false
                );
            }
        }

        var books = new List<Domain.Cookbooks.Cookbook>();
        foreach (var listing in await cookbooks.ListAsync(householdId, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await cookbooks.FindAsync(householdId, listing.Id, cancellationToken) is { } book)
                books.Add(book);
        }
        counts.Cookbooks = books.Count;
        yield return ArchiveEntry.FromBytes(
            "cookbooks.json",
            exportedAt,
            CookbooksJson.Write(books, written)
        );

        yield return ArchiveEntry.FromBytes(
            "manifest.json",
            exportedAt,
            ArchiveManifestJson.Write(exportedAt, householdName, counts)
        );
    }
}
