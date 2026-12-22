using System.Text.RegularExpressions;

namespace KungFood.Acceptance.Support;

internal static partial class Artifacts
{
    /// <summary>Gets the scenario's folder under TestResults, which CI uploads.</summary>
    public static string GetScenarioDirectory(string scenario)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "KungFood.slnx")))
            dir = dir.Parent;
        var path = Path.Combine(
            dir?.FullName ?? AppContext.BaseDirectory,
            "TestResults",
            "acceptance-artifacts",
            MatchUnsafeCharacters().Replace(scenario, "-").Trim('-')
        );
        Directory.CreateDirectory(path);
        return path;
    }

    [GeneratedRegex("[^A-Za-z0-9]+")]
    private static partial Regex MatchUnsafeCharacters();
}
