namespace KungFood.Web.Tests;

/// <summary>The folder that holds the solution file.</summary>
internal static class RepositoryRoot
{
    /// <summary>Finds the folder by walking up from the test program.</summary>
    public static string FindRoot()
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
