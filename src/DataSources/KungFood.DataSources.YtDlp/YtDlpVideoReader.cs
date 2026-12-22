using System.ComponentModel;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.YtDlp;

/// <summary>
/// Reads a video's information and captions by running yt-dlp, at most two videos at once, each in a temporary directory that is
/// deleted afterwards.
/// </summary>
internal sealed class YtDlpVideoReader(
    ILogger<YtDlpVideoReader> logger,
    string program = "yt-dlp",
    TimeSpan? timeLimit = null
) : IVideoReader
{
    // The code of "no such file", on Unix and on Windows.
    private const int NotFound = 2;

    private static readonly string[] Common =
    [
        "--ignore-config",
        "--no-plugin-dirs",
        "--no-cache-dir",
        "--no-playlist",
        "--skip-download",
        "--ignore-no-formats-error",
        "--no-progress",
        "--socket-timeout",
        "15",
        "--retries",
        "1",
    ];

    private readonly TimeSpan _timeLimit = timeLimit ?? TimeSpan.FromSeconds(40);
    private readonly SemaphoreSlim _runs = new(2);

    public async Task<Video?> ReadAsync(
        string videoId,
        CancellationToken cancellationToken = default
    )
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_timeLimit);
        var run = new YtDlpRun();
        try
        {
            await _runs.WaitAsync(limit.Token);
            try
            {
                var directory = Directory.CreateTempSubdirectory("kungfood-ytdlp-").FullName;
                try
                {
                    return await ReadVideoAsync(
                        directory,
                        videoId,
                        run,
                        limit.Token,
                        cancellationToken
                    );
                }
                finally
                {
                    DeleteDirectory(directory);
                }
            }
            finally
            {
                _runs.Release();
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogProblem("took too long", run);
            return null;
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == NotFound)
        {
            logger.LogInformation(
                "yt-dlp is not on the PATH, so the video's page is read instead."
            );
            return null;
        }
        catch (Exception exception)
            when (exception is not (OperationCanceledException or OutOfMemoryException))
        {
            LogProblem($"gave no usable answer ({exception.GetType().Name})", run);
            return null;
        }
    }

    private async Task<Video?> ReadVideoAsync(
        string directory,
        string videoId,
        YtDlpRun run,
        CancellationToken limit,
        CancellationToken cancellationToken
    )
    {
        await YtDlpProcess.RunAsync(
            program,
            directory,
            [
                .. Common,
                "--write-info-json",
                "-o",
                Path.Combine(directory, "video.%(ext)s"),
                "--",
                YouTubeAddress.BuildWatchUrl(videoId).AbsoluteUri,
            ],
            run,
            limit
        );
        if (run.ExitCode != 0)
        {
            LogProblem("failed", run);
            return null;
        }

        var infoFile = Path.Combine(directory, "video.info.json");
        if (await YtDlpFiles.ReadInfoAsync(infoFile, limit) is not { } info)
        {
            LogProblem("gave a video with no title", run);
            return null;
        }

        var language = CaptionLanguage.Choose(
            info.WrittenCaptions,
            info.AutomaticCaptions,
            info.Language
        );
        var transcript = language is null
            ? null
            : await DownloadTranscriptAsync(
                directory,
                infoFile,
                language,
                limit,
                cancellationToken
            );
        if (string.IsNullOrWhiteSpace(info.Description) && transcript is null)
        {
            LogProblem("gave a video with no description and no captions", run);
            return null;
        }

        return new Video(
            videoId,
            info.Title,
            info.Channel,
            info.Description,
            transcript,
            info.ImageUrl
        );
    }

    /// <summary>
    /// Downloads one language of the video's captions and returns their text. Logs a failure or a timeout and returns null, so the
    /// video keeps its description.
    /// </summary>
    private async Task<string?> DownloadTranscriptAsync(
        string directory,
        string infoFile,
        string language,
        CancellationToken limit,
        CancellationToken cancellationToken
    )
    {
        var run = new YtDlpRun();
        try
        {
            await YtDlpProcess.RunAsync(
                program,
                directory,
                [
                    .. Common,
                    "--write-subs",
                    "--write-auto-subs",
                    "--sub-langs",
                    language,
                    "--sub-format",
                    "json3",
                    "-o",
                    Path.Combine(directory, "captions.%(ext)s"),
                    "--load-info-json",
                    infoFile,
                ],
                run,
                limit
            );
            if (run.ExitCode == 0)
                return await YtDlpFiles.ReadTranscriptAsync(
                    Path.Combine(directory, $"captions.{language}.json3"),
                    limit
                );

            LogProblem("failed to get the captions", run);
        }
        catch (Exception exception)
            when (exception is not OutOfMemoryException
                && !cancellationToken.IsCancellationRequested
            )
        {
            LogProblem($"gave no usable captions ({exception.GetType().Name})", run);
        }

        return null;
    }

    private void LogProblem(string what, YtDlpRun run) =>
        logger.LogWarning(
            "yt-dlp {Problem}. Exit code {ExitCode}: {Error}",
            what,
            run.ExitCode,
            run.LastError
        );

    private void DeleteDirectory(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The directory {Directory} was not removed.", directory);
        }
    }
}
