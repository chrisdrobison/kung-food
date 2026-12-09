using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;

namespace KungFood.DataSources.Postgres.RecipePhotos;

public sealed class RecipePhoto
{
    public Guid HouseholdId { get; set; }

    public Guid RecipeId { get; set; }

    public Guid Id { get; set; }

    public Guid OriginalBlobId { get; set; }

    public ImageFormat Format { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public RecipePhotoState State { get; set; }

    public RecipePhotoFailure? Failure { get; set; }

    public string? Placeholder { get; set; }

    public string Variants { get; set; } = "[]";

    public Guid AddedBy { get; set; }

    public DateTimeOffset AddedAt { get; set; }
}
