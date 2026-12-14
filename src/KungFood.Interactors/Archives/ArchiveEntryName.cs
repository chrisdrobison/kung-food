using KungFood.Domain.Archives;

namespace KungFood.Interactors.Archives;

/// <summary>Which entry names are safe and which of them the ADR 0042 layout reads.</summary>
internal static class ArchiveEntryName
{
    public static bool IsSafe(string name)
    {
        if (name.Length == 0 || name.Length > ArchiveRules.EntryNameMaxLength)
            return false;
        if (name[0] == '/' || name.Contains('\\') || name.Any(c => char.IsControl(c)))
            return false;
        if (name.Length >= 2 && char.IsAsciiLetter(name[0]) && name[1] == ':')
            return false;
        return !name.Split('/').Any(segment => segment == "..");
    }

    public static bool IsManifest(string name) => name == ArchiveRules.Manifest;

    public static bool IsCookbooks(string name) => name == ArchiveRules.Cookbooks;

    public static bool IsRecipe(string name) =>
        IsFileIn(name, ArchiveRules.RecipesFolder)
        && name.EndsWith(".jsonld", StringComparison.Ordinal);

    public static bool IsCookLog(string name) =>
        IsFileIn(name, ArchiveRules.CookLogFolder)
        && name.EndsWith(".json", StringComparison.Ordinal);

    public static bool IsPhoto(string name) => IsFileIn(name, ArchiveRules.PhotosFolder);

    private static bool IsFileIn(string name, string folder) =>
        name.Length > folder.Length
        && name.StartsWith(folder, StringComparison.Ordinal)
        && !name.AsSpan(folder.Length).Contains('/');
}
