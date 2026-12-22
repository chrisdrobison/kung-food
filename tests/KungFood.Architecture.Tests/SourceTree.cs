using System.Text.Json;
using System.Xml.Linq;

namespace KungFood.Architecture.Tests;

internal static class SourceTree
{
    public static readonly string Root = FindRoot();

    private static readonly HashSet<string> SkippedDirectories =
    [
        "bin",
        "obj",
        "node_modules",
        "Migrations",
        "Generated",
        ".git",
    ];

    public static IReadOnlyList<string> Projects() =>
        [
            .. new[] { "src", Path.Combine("src", "DataSources") }
                .Select(area => Path.Combine(Root, area))
                .Where(Directory.Exists)
                .SelectMany(area => Directory.EnumerateDirectories(area, "KungFood.*"))
                .SelectMany(dir => Directory.EnumerateFiles(dir, "KungFood.*.csproj"))
                .Select(Name)
                .Order(),
        ];

    public static IReadOnlyList<string> ProjectReferences(string project, string area = "src") =>
        [
            .. XDocument
                .Load(ProjectFile(project, area))
                .Descendants("ProjectReference")
                .Select(r => Name(r.Attribute("Include")!.Value.Replace('\\', '/'))),
        ];

    // Added to every project by Directory.Packages.props; they run at build time and ship no code.
    private static readonly string[] BuildTools = ["CSharpier.MsBuild"];

    /// <summary>Reads every package the project resolves, transitive ones included, build tools excluded.</summary>
    public static IReadOnlyList<string> ResolvedPackages(string project, string area = "src")
    {
        var assets = Path.Combine(ProjectDirectory(project, area), "obj", "project.assets.json");
        using var json = JsonDocument.Parse(File.ReadAllText(assets));
        return
        [
            .. json
                .RootElement.GetProperty("libraries")
                .EnumerateObject()
                .Where(l => l.Value.GetProperty("type").GetString() == "package")
                .Select(l => l.Name.Split('/')[0])
                .Except(BuildTools),
        ];
    }

    /// <summary>Reads hand-written C# under the folders, skipping build output, migrations and generated code.</summary>
    public static IReadOnlyList<SourceFile> CSharpFiles(params string[] areas) =>
        [
            .. areas
                .SelectMany(area => Walk(Path.Combine(Root, area)))
                .Where(path =>
                    !path.EndsWith(".g.cs", StringComparison.Ordinal)
                    && !path.EndsWith(".feature.cs", StringComparison.Ordinal)
                )
                .Select(path => new SourceFile(
                    Path.GetRelativePath(Root, path).Replace('\\', '/'),
                    File.ReadAllText(path)
                ))
                .OrderBy(file => file.Path, StringComparer.Ordinal),
        ];

    private static IEnumerable<string> Walk(string directory)
    {
        if (!Directory.Exists(directory))
            yield break;

        foreach (var file in Directory.EnumerateFiles(directory, "*.cs"))
            yield return file;

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            if (SkippedDirectories.Contains(Path.GetFileName(child)))
                continue;

            foreach (var file in Walk(child))
                yield return file;
        }
    }

    private static string ProjectDirectory(string project, string area) =>
        new[]
        {
            Path.Combine(Root, area, $"KungFood.{project}"),
            Path.Combine(Root, area, "DataSources", $"KungFood.{project}"),
        }.FirstOrDefault(Directory.Exists)
        ?? throw new DirectoryNotFoundException(
            $"No project folder for KungFood.{project} under {area}."
        );

    private static string ProjectFile(string project, string area) =>
        Path.Combine(ProjectDirectory(project, area), $"KungFood.{project}.csproj");

    private static string Name(string path) =>
        Path.GetFileNameWithoutExtension(path)["KungFood.".Length..];

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "KungFood.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new InvalidOperationException(
                "KungFood.slnx not found above the test directory."
            );
    }
}
