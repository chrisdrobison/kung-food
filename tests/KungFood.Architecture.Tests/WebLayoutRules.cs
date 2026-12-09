namespace KungFood.Architecture.Tests;

// The root of the web project holds the entry point and the assembly attributes; the rest has a folder.
public class WebLayoutRules
{
    private static readonly string WebDirectory = Path.Combine(
        SourceTree.Root,
        "src",
        "KungFood.Web"
    );

    private static readonly string[] RootFiles = ["Program.cs", "AssemblyInfo.cs"];

    [Test]
    public async Task The_web_project_has_folders_to_check()
    {
        await Assert
            .That(Directory.EnumerateDirectories(WebDirectory).Count())
            .IsGreaterThan(3)
            .Because("src/KungFood.Web holds almost no folders, so the rule below checks nothing.");
        await Assert
            .That(File.Exists(Path.Combine(WebDirectory, "Program.cs")))
            .IsTrue()
            .Because("src/KungFood.Web/Program.cs was not found where the rule below looks.");
    }

    [Test]
    public async Task The_root_of_the_web_project_holds_only_Program_and_AssemblyInfo()
    {
        var strays = Directory
            .EnumerateFiles(WebDirectory, "*.cs", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName)
            .Where(name => !RootFiles.Contains(name))
            .Select(name => $"src/KungFood.Web/{name}")
            .Order();

        await Assert
            .That(strays)
            .IsEmpty()
            .Because(
                "The root of src/KungFood.Web holds Program.cs and AssemblyInfo.cs only. Put each other file in a folder named for what it holds (Mapping/, Problems/, Hosting/, Auth/, Controllers/)."
            );
    }
}
