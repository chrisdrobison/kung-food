namespace KungFood.Interactors.Export;

/// <summary>What an archive holds so far, counted as each file is handed on.</summary>
internal sealed class ArchiveCounts
{
    public int Recipes { get; set; }

    public int Versions { get; set; }

    public int Photos { get; set; }

    public int PhotosSkipped { get; set; }

    public int Cookbooks { get; set; }

    public int CookLogEntries { get; set; }
}
