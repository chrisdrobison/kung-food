namespace KungFood.Domain.Imports;

/// <summary>What a Paprika export file may be. Sizes are of bytes actually read, never of what the zip says about itself. See ADR 0067.</summary>
public static class PaprikaRules
{
    public const string EntrySuffix = ".paprikarecipe";

    /// <summary>The largest Paprika file accepted, in bytes.</summary>
    public const long FileMaxBytes = 50L * 1024 * 1024;

    /// <summary>The most recipes read from one Paprika file.</summary>
    public const int MaxRecipes = 500;

    /// <summary>The zip's whole entry count, junk included; the same cap as a Word file.</summary>
    public const int ZipMaxEntries = ImportFileTypes.DocxMaxEntries;

    /// <summary>Out of one zip entry and out of its gzip: the archive's entry limit.</summary>
    public const long EntryMaxBytes = 20L * 1024 * 1024;

    /// <summary>All entries together, gunzipped: the archive's total limit.</summary>
    public const long TotalMaxBytes = 256L * 1024 * 1024;

    /// <summary>A gzip that expands over this many times its size, once over <see cref="RatioFloorBytes"/>, is refused: the archive's guard.</summary>
    public const int CompressionRatioMax = 200;

    public const long RatioFloorBytes = 1024 * 1024;

    public const int JsonMaxDepth = 16;

    /// <summary>The longest name of an unreadable entry that is shown.</summary>
    public const int EntryNameShownMaxLength = 120;
}
