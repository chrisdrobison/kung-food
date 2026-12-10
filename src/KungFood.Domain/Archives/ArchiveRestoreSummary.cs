namespace KungFood.Domain.Archives;

/// <summary>What bringing an archive in did. <paramref name="AlreadyHere"/> counts the recipes the household already had.</summary>
public sealed record ArchiveRestoreSummary(
    int Added,
    int AlreadyHere,
    int PhotosAdded,
    IReadOnlyList<ArchiveUnreadable> Unreadable,
    IReadOnlyList<string> CookbooksMade,
    IReadOnlyList<string> CookbooksFilled
);
