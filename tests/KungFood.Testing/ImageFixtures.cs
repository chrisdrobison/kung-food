namespace KungFood.Testing;

/// <summary>The photos in <c>tests/fixtures/images</c>. Where each came from is in that folder's SOURCES.md.</summary>
public static class ImageFixtures
{
    private static readonly string Folder = FindFolder();

    public static byte[] Read(string name) => File.ReadAllBytes(Path.Combine(Folder, name));

    public static MemoryStream Open(string name) => new(Read(name));

    private static string FindFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "KungFood.slnx")))
            dir = dir.Parent;

        return Path.Combine(
            dir?.FullName
                ?? throw new InvalidOperationException(
                    "KungFood.slnx not found above the test directory."
                ),
            "tests",
            "fixtures",
            "images"
        );
    }
}
