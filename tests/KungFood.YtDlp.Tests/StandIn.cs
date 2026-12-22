using KungFood.DataSources.YtDlp;
using Microsoft.Extensions.Logging.Abstractions;

namespace KungFood.YtDlp.Tests;

// Stands in for yt-dlp: a shell script that records what it was given and writes what the test chose.
// A run with --load-info-json is the "captions" step, any other the "info" step.
internal sealed class StandIn : IDisposable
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

    public StandIn() => File.CreateSymbolicLink(Program, Shared.Value);

    public string Program => PathOf("yt-dlp");

    public string PathOf(string name) => Path.Combine(_directory.FullName, name);

    public YtDlpVideoReader Reader(TimeSpan? timeLimit = null) =>
        new(NullLogger<YtDlpVideoReader>.Instance, Program, timeLimit);

    /// <summary>The info step writes this as the video's information.</summary>
    public void Answers(string infoJson)
    {
        File.WriteAllText(PathOf("info.json"), infoJson);
        Does("info", """cp "$here/info.json" video.info.json""");
    }

    public void Captions(string json3)
    {
        File.WriteAllText(PathOf("captions.json3"), json3);
        Does("captions", """cp "$here/captions.json3" "captions.$lang.json3" """);
    }

    public void Does(string step, string shell) =>
        File.WriteAllText(PathOf($"{step}.sh"), shell + "\n");

    public bool Ran(string step) => File.Exists(PathOf($"{step}.args"));

    public string[] Arguments(string step) => File.ReadAllLines(PathOf($"{step}.args"));

    public Dictionary<string, string> Environment(string step) =>
        File.ReadAllLines(PathOf($"{step}.env"))
            .Select(line => line.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => pair[1]);

    /// <summary>The directory the reader gave the run to write in.</summary>
    public string WorkDirectory(string step = "info")
    {
        var arguments = Arguments(step);
        return Path.GetDirectoryName(arguments[Array.IndexOf(arguments, "-o") + 1])!;
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
