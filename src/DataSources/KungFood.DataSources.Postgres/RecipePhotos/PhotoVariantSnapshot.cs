namespace KungFood.DataSources.Postgres.RecipePhotos;

/// <summary>One variant of a photo as written in the JSON kept on its row.</summary>
internal sealed record PhotoVariantSnapshot(
    int Edge,
    int Width,
    int Height,
    string Format,
    Guid Blob,
    long Bytes
);
