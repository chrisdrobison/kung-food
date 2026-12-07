using System.Text.Json;
using System.Xml.Linq;

namespace KungFood.Architecture.Tests;

internal static class SourceTree
{
    public static readonly string Root = FindRoot();

    public static IReadOnlyList<string> Projects() =>
        Directory.Exists(Path.Combine(Root, "src"))
            ? [.. Directory.EnumerateDirectories(Path.Combine(Root, "src"), "KungFood.*")
                .SelectMany(dir => Directory.EnumerateFiles(dir, "KungFood.*.csproj"))
                .Select(Name)
                .Order()]
            : [];

    public static IReadOnlyList<string> ProjectReferences(string project, string area = "src") =>
        [.. XDocument.Load(ProjectFile(project, area))
            .Descendants("ProjectReference")
            .Select(r => Name(r.Attribute("Include")!.Value.Replace('\\', '/')))];

    // Every package the project resolves, including transitive ones.
    public static IReadOnlyList<string> ResolvedPackages(string project, string area = "src")
    {
        var assets = Path.Combine(Root, area, $"KungFood.{project}", "obj", "project.assets.json");
        using var json = JsonDocument.Parse(File.ReadAllText(assets));
        return [.. json.RootElement.GetProperty("libraries").EnumerateObject()
            .Where(l => l.Value.GetProperty("type").GetString() == "package")
            .Select(l => l.Name.Split('/')[0])];
    }

    private static string ProjectFile(string project, string area) =>
        Path.Combine(Root, area, $"KungFood.{project}", $"KungFood.{project}.csproj");

    private static string Name(string path) =>
        Path.GetFileNameWithoutExtension(path)["KungFood.".Length..];

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "KungFood.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("KungFood.slnx not found above the test directory.");
    }
}
