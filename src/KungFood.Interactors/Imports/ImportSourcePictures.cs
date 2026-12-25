using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Interactors.Storage;
using KungFood.Repositories;

namespace KungFood.Interactors.Imports;

/// <summary>The pictures a drafted import's draft was read from, for the member to check it against.</summary>
internal static class ImportSourcePictures
{
    /// <summary>
    /// Lists them in the order the model was sent them, each as a function reading its original bytes. Empty unless the import
    /// is waiting for review and was read from a photo or a Word file of pictures; a scanned PDF has none.
    /// </summary>
    public static async Task<IReadOnlyList<Func<Task<byte[]?>>>> ListAsync(
        Guid householdId,
        Import import,
        HouseholdFiles blobs,
        IDocumentPictureReader pictures,
        CancellationToken cancellationToken
    )
    {
        if (
            import
                is not {
                    Kind: ImportSourceKind.File,
                    Status: ImportStatus.Drafted,
                    Draft.Method: ExtractionSource.ImageRead,
                    Snapshot: { } snapshot
                }
            || ImportFileTypes.FindKind(snapshot.ContentType) is not { } kind
            || kind == ImportFileKind.Pdf
        )
            return [];

        if (kind.IsPicture())
            return
            [
                async () =>
                    (await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken))?.Content,
            ];

        if (await blobs.ReadAsync(householdId, snapshot.Blob, cancellationToken) is not { } file)
            return [];

        var found = pictures.ReadPictures(file.Content, kind);
        return found.IsFailed
            ? []
            :
            [
                .. found.Pictures.Images.Select(picture =>
                    (Func<Task<byte[]?>>)(() => Task.FromResult<byte[]?>(picture.Content))
                ),
            ];
    }
}
