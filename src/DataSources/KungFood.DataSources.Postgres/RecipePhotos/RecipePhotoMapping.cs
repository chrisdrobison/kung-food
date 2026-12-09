using System.Text.Json;
using KungFood.Domain.Blobs;
using KungFood.Domain.RecipePhotos;

namespace KungFood.DataSources.Postgres.RecipePhotos;

internal static class RecipePhotoMapping
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string WriteVariants(IReadOnlyList<PhotoVariant> variants) =>
        JsonSerializer.Serialize(
            variants.Select(v => new PhotoVariantSnapshot(
                v.Edge,
                v.Width,
                v.Height,
                v.Format.ToString(),
                v.Blob.Value,
                v.Bytes
            )),
            Options
        );

    public static RecipePhoto ToRow(this Domain.RecipePhotos.RecipePhoto photo, Guid householdId) =>
        new()
        {
            HouseholdId = householdId,
            RecipeId = photo.RecipeId,
            Id = photo.Id,
            OriginalBlobId = photo.Original.Value,
            Format = photo.Format,
            Width = photo.Width,
            Height = photo.Height,
            State = photo.State,
            Failure = photo.Failure,
            Placeholder = photo.Placeholder,
            Variants = WriteVariants(photo.Variants),
            AddedBy = photo.AddedBy,
            AddedAt = photo.AddedAt,
        };

    public static Domain.RecipePhotos.RecipePhoto ToDomain(this RecipePhoto row) =>
        new(
            row.Id,
            row.RecipeId,
            new BlobId(row.OriginalBlobId),
            row.Format,
            row.Width,
            row.Height,
            row.State,
            row.AddedBy,
            row.AddedAt,
            row.Placeholder,
            [
                .. (
                    JsonSerializer.Deserialize<List<PhotoVariantSnapshot>>(row.Variants, Options)
                    ?? []
                ).Select(v => new PhotoVariant(
                    v.Edge,
                    v.Width,
                    v.Height,
                    Enum.Parse<PhotoVariantFormat>(v.Format),
                    new BlobId(v.Blob),
                    v.Bytes
                )),
            ],
            row.Failure
        );
}
