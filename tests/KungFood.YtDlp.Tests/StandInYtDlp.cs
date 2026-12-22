using KungFood.DataSources.YtDlp;
using Microsoft.Extensions.Logging.Abstractions;

namespace KungFood.YtDlp.Tests;

/// <summary>
/// Stands in for yt-dlp with a shell script that records its arguments and environment and then runs what the test set. A run with
/// --load-info-json is the "captions" step, any other the "info" step.
/// </summary>
internal sealed class StandInYtDlp : IDisposable
{
    public const string Id = "aB3_dE-6gH9";

    private const string Script = """
        #!/bin/sh
        here=$(dirname "$0")
        step=info
        lang=
        previous=
        for argument in "$@"; do
          [ "$argument" = "--load-info-json" ] && step=captions
          [ "$previous" = "--sub-langs" ] && lang=$argument
          previous=$argument
        done
        printf '%s\n' "$@" > "$here/$step.args"
        env > "$here/$step.env"
        [ -f "$here/$step.sh" ] || exit 1
        . "$here/$step.sh"

        """;

    // Written once and linked to, so that no test runs a file another is still writing.
    private static readonly Lazy<string> Shared = new(() =>
    {
        var path = Path.Combine(
            Directory.CreateTempSubdirectory("kungfood-standin-").FullName,
            "yt-dlp"
        );
        File.WriteAllText(path, Script.ReplaceLineEndings("\n"));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return path;
    });

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory(
        "kungfood-standin-test-"
    );

    public StandInYtDlp() => File.CreateSymbolicLink(Program, Shared.Value);

    public string Program => GetPath("yt-dlp");

    public string GetPath(string name) => Path.Combine(_directory.FullName, name);

    public YtDlpVideoReader CreateReader(TimeSpan? timeLimit = null) =>
        new(NullLogger<YtDlpVideoReader>.Instance, Program, timeLimit);

    /// <summary>Makes the info step write this as the video's information.</summary>
    public void ServeInfo(string infoJson)
    {
        File.WriteAllText(GetPath("info.json"), infoJson);
        SetScript("info", """cp "$here/info.json" video.info.json""");
    }

    public void ServeCaptions(string json3)
    {
        File.WriteAllText(GetPath("captions.json3"), json3);
        SetScript("captions", """cp "$here/captions.json3" "captions.$lang.json3" """);
    }

    public void SetScript(string step, string shell) =>
        File.WriteAllText(GetPath($"{step}.sh"), shell + "\n");

    public bool HasRun(string step) => File.Exists(GetPath($"{step}.args"));

    public string[] ReadArguments(string step) => File.ReadAllLines(GetPath($"{step}.args"));

    public Dictionary<string, string> ReadEnvironment(string step) =>
        File.ReadAllLines(GetPath($"{step}.env"))
            .Select(line => line.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => pair[1]);

    /// <summary>Returns the directory the reader told the run to write in.</summary>
    public string GetWorkDirectory(string step = "info")
    {
        var arguments = ReadArguments(step);
        return Path.GetDirectoryName(arguments[Array.IndexOf(arguments, "-o") + 1])!;
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
