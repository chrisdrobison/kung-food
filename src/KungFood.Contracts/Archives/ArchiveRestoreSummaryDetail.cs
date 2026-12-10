namespace KungFood.Contracts;

/// <summary>What bringing an archive in did.</summary>
/// <param name="Added">How many recipes were added.</param>
/// <param name="AlreadyHere">How many recipes the household already had, with the same title and content.</param>
/// <param name="PhotosAdded">How many recipe photos were added.</param>
/// <param name="Unreadable">The files that could not be brought in, each with why.</param>
/// <param name="CookbooksMade">The names of the cookbooks that were made.</param>
/// <param name="CookbooksFilled">The names of the cookbooks that already existed and were given recipes they lacked.</param>
public sealed record ArchiveRestoreSummaryDetail(
    int Added,
    int AlreadyHere,
    int PhotosAdded,
    IReadOnlyList<ArchiveUnreadableDetail> Unreadable,
    IReadOnlyList<string> CookbooksMade,
    IReadOnlyList<string> CookbooksFilled
);
