using System.Text.RegularExpressions;

namespace KungFood.Domain.Imports;

/// <summary>What a Google Drive file id looks like.</summary>
public static partial class DriveFileIds
{
    public const int MaxLength = 200;

    public static bool IsValid(string? id) => id is not null && Pattern().IsMatch(id);

    [GeneratedRegex("^[A-Za-z0-9_-]{1,200}$")]
    private static partial Regex Pattern();
}
