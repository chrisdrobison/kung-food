namespace KungFood.Domain.Imports;

/// <summary>Where the copy of a page's photo stands. An import with no image address has no state at all.</summary>
public enum ImportImageState
{
    /// <summary>The photo is being fetched in the background; the draft is already offered.</summary>
    Fetching,

    /// <summary>A copy of the photo and a small preview are kept in the household's blob store.</summary>
    Kept,

    /// <summary>No copy was kept; <see cref="ImportImage.Failure"/> says why.</summary>
    Failed,
}
