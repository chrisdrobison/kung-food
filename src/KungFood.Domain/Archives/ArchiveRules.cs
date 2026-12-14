namespace KungFood.Domain.Archives;

/// <summary>What an archive brought in may be. The sizes are of bytes actually read, never of what the archive says about itself. See ADR 0043.</summary>
public static class ArchiveRules
{
    public const long UploadMaxBytes = 100L * 1024 * 1024;

    public const int EntryCountMax = 10_000;

    public const long EntryMaxBytes = 20L * 1024 * 1024;

    public const long TotalMaxBytes = 256L * 1024 * 1024;

    /// <summary>An entry that reads as more than this many times its compressed size is refused, once it is over <see cref="RatioFloorBytes"/>.</summary>
    public const int CompressionRatioMax = 200;

    public const long RatioFloorBytes = 1024 * 1024;

    public const int EntryNameMaxLength = 260;

    public const int FileNameMaxLength = 200;

    public const int ListLimit = 10;

    public const string Manifest = "manifest.json";

    public const string Cookbooks = "cookbooks.json";

    public const string RecipesFolder = "recipes/";

    public const string PhotosFolder = "photos/";

    public const string CookLogFolder = "cooklog/";

    /// <summary>The name an upload arrived with: its last path segment, trimmed, cut to <see cref="FileNameMaxLength"/>; null when nothing is left.</summary>
    public static string? CleanFileName(string? name)
    {
        var last = (name ?? "").Split('/', '\\')[^1].Trim();
        if (last.Any(char.IsControl))
            last = new string([.. last.Where(c => !char.IsControl(c))]);
        return last.Length == 0 ? null
            : last.Length > FileNameMaxLength ? last[..FileNameMaxLength]
            : last;
    }
}
