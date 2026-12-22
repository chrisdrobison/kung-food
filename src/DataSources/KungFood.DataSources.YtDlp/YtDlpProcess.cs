using System.Diagnostics;

namespace KungFood.DataSources.YtDlp;

/// <summary>
/// Runs yt-dlp as a child process.
/// </summary>
internal static class YtDlpProcess
{
    private const int MaxErrorLength = 300;

    /// <summary>
    /// Runs the program in a directory, waits for it to end and records its exit code and last error line in
    /// <paramref name="run"/>. The program gets the server's PATH and none of its other environment variables, which hold secrets.
    /// Kills the whole process tree when cancelled.
    /// </summary>
    public static async Task RunAsync(
        string program,
        string directory,
        IEnumerable<string> arguments,
        YtDlpRun run,
        CancellationToken cancellationToken
    )
    {
        var start = new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment.Clear();
        start.Environment["PATH"] = Environment.GetEnvironmentVariable("PATH");
        foreach (var name in new[] { "HOME", "TMPDIR", "TEMP", "TMP" })
            start.Environment[name] = directory;
        if (OperatingSystem.IsWindows())
            start.Environment["SystemRoot"] = Environment.GetEnvironmentVariable("SystemRoot");

        cancellationToken.ThrowIfCancellationRequested();
        using var process = Process.Start(start)!;
        try
        {
            process.StandardInput.Close();
            var output = process.StandardOutput.BaseStream.CopyToAsync(
                Stream.Null,
                cancellationToken
            );
            var errors = KeepLastLineAsync(process.StandardError, run, cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            run.ExitCode = process.ExitCode;
            await Task.WhenAll(output, errors);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            run.ExitCode = process.ExitCode;
            throw;
        }
    }

    private static async Task KeepLastLineAsync(
        StreamReader errors,
        YtDlpRun run,
        CancellationToken cancellationToken
    )
    {
        while (await errors.ReadLineAsync(cancellationToken) is { } line)
        {
            if (!string.IsNullOrWhiteSpace(line))
                run.LastError = line.Length > MaxErrorLength ? line[..MaxErrorLength] : line;
        }
    }
}
