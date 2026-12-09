namespace KungFood.Contracts;

/// <summary>
/// The copy of the photo a web page gave, kept beside the import. It is shown from the household's own storage, never from the page's address.
/// Only an import from a web address whose draft names an image has one.
/// </summary>
/// <param name="State">Fetching while the photo is fetched in the background, then kept or failed.</param>
/// <param name="Width">The width in pixels of the upright photo; 0 unless the state is kept.</param>
/// <param name="Height">The height in pixels of the upright photo; 0 unless the state is kept.</param>
/// <param name="Version">A token that changes when the copy does. Send it as <c>?v=</c> when asking for the preview so a cached copy is never stale.</param>
/// <param name="FailureReason">A sentence saying why no copy was kept; null unless the state is failed.</param>
public sealed record ImportImageDetail(
    ImportImageState State,
    int Width,
    int Height,
    string Version,
    string? FailureReason
);
