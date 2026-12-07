namespace KungFood.Imaging.Measurement;

internal static class FixtureFolder
{
    public static string Find()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "KungFood.slnx")))
            dir = dir.Parent;

        return Path.Combine(
            dir?.FullName
                ?? throw new InvalidOperationException("KungFood.slnx not found above the output."),
            "tests",
            "fixtures",
            "images"
        );
    }
}
