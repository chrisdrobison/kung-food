using System.Diagnostics;
using System.Text.Json;
using KungFood.Domain.Imports;

namespace KungFood.YtDlp.Tests;

public class ReadingAVideo
{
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

    private const string Json3 = """
        {"events":[
          {"tStartMs":0},
          {"segs":[{"utf8":"today we "},{"utf8":" boil   the noodles"}]},
          {"segs":[{"utf8":"\n"}]},
          {"segs":[{"utf8":"then we\ntoss them"}]}
        ]}
        """;

    private static string BuildInfo(
        object? title = null,
        string[]? written = null,
        string[]? automatic = null,
        string? channel = "Example Cook"
    ) =>
        JsonSerializer.Serialize(
            new
            {
                id = StandInYtDlp.Id,
                title = title ?? "Peanut Noodles",
                channel,
                uploader = "example_uploader",
                description = "200 g noodles\n2 tbsp lime juice",
                thumbnail = "https://images.example/noodles.jpg",
                language = (string?)null,
                subtitles = (written ?? []).ToDictionary(key => key, _ => Array.Empty<object>()),
                automatic_captions = (automatic ?? []).ToDictionary(
                    key => key,
                    _ => Array.Empty<object>()
                ),
            }
        );

    private static Video CreateExpectedVideo(string? transcript) =>
        new(
            StandInYtDlp.Id,
            "Peanut Noodles",
            "Example Cook",
            "200 g noodles\n2 tbsp lime juice",
            transcript,
            "https://images.example/noodles.jpg"
        );

    [Test]
    public async Task A_video_is_read_with_its_captions_one_line_to_an_event()
    {
        using var standIn = new StandInYtDlp();
        standIn.ServeInfo(BuildInfo(written: ["en"]));
        standIn.ServeCaptions(Json3);

        var video = await standIn.CreateReader().ReadAsync(StandInYtDlp.Id);

        await Assert
            .That(video)
            .IsEqualTo(CreateExpectedVideo("today we boil the noodles\nthen we toss them"));
    }

    [Test]
    public async Task Only_the_video_id_reaches_the_program_and_the_two_steps_ask_for_the_information_then_the_captions()
    {
        using var standIn = new StandInYtDlp();
        standIn.ServeInfo(BuildInfo(written: ["en"]));
        standIn.ServeCaptions(Json3);

        await standIn.CreateReader().ReadAsync(StandInYtDlp.Id);

        var directory = standIn.GetWorkDirectory();
        await Assert
            .That(standIn.ReadArguments("info"))
            .IsEquivalentTo(
                [
                    .. Common,
                    "--write-info-json",
                    "-o",
                    $"{directory}/video.%(ext)s",
                    "--",
                    "https://www.youtube.com/watch?v=aB3_dE-6gH9",
                ],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert
            .That(standIn.ReadArguments("captions"))
            .IsEquivalentTo(
                [
                    .. Common,
                    "--write-subs",
                    "--write-auto-subs",
                    "--sub-langs",
                    "en",
                    "--sub-format",
                    "json3",
                    "-o",
                    $"{directory}/captions.%(ext)s",
                    "--load-info-json",
                    $"{directory}/video.info.json",
                ],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_video_with_no_captions_is_read_without_a_transcript_and_without_a_second_step()
    {
        using var standIn = new StandInYtDlp();
        standIn.ServeInfo(BuildInfo(written: ["live_chat"]));

        var video = await standIn.CreateReader().ReadAsync(StandInYtDlp.Id);

        await Assert.That(video).IsEqualTo(CreateExpectedVideo(null));
        await Assert.That(standIn.HasRun("captions")).IsFalse();
    }

    [Test]
    public async Task The_uploader_stands_in_for_a_missing_channel()
    {
        using var standIn = new StandInYtDlp();
        standIn.ServeInfo(BuildInfo(channel: null));

        var video = await standIn.CreateReader().ReadAsync(StandInYtDlp.Id);

        await Assert.That(video!.Channel).IsEqualTo("example_uploader");
    }

    [Test]
    [Arguments("exit 1")]
    [Arguments("printf 'not json' > video.info.json")]
    [Arguments("")]
    public async Task Captions_that_cannot_be_read_leave_the_video_without_a_transcript(
        string shell
    )
    {
        using var standIn = new StandInYtDlp();
        standIn.ServeInfo(BuildInfo(written: ["en"]));
        standIn.SetScript("captions", shell.Replace("video.info.json", "captions.en.json3"));

        var video = await standIn.CreateReader().ReadAsync(StandInYtDlp.Id);

        await Assert.That(video).IsEqualTo(CreateExpectedVideo(null));
        await Assert.That(Directory.Exists(standIn.GetWorkDirectory())).IsFalse();
    }

    [Test]
    public async Task Captions_that_take_too_long_leave_the_video_without_a_transcript()
    {
        using var standIn = new StandInYtDlp();
        standIn.ServeInfo(BuildInfo(written: ["en"]));
        standIn.SetScript("captions", "sleep 30");

        var video = await standIn.CreateReader(TimeSpan.FromSeconds(3)).ReadAsync(StandInYtDlp.Id);

        await Assert.That(video).IsEqualTo(CreateExpectedVideo(null));
    }

    [Test]
    public async Task A_run_that_fails_gives_nothing_and_leaves_no_files()
    {
        using var standIn = new StandInYtDlp();
        standIn.SetScript("info", "echo 'ERROR: unavailable' >&2; exit 1");

        var video = await standIn.CreateReader().ReadAsync(StandInYtDlp.Id);

        await Assert.That(video).IsNull();
        await Assert.That(standIn.HasRun("info")).IsTrue();
        await Assert.That(Directory.Exists(standIn.GetWorkDirectory())).IsFalse();
    }

    [Test]
    [Arguments("printf 'not json' > video.info.json")]
    [Arguments("printf '[]' > video.info.json")]
    [Arguments("""printf '{"title":5}' > video.info.json""")]
    [Arguments("""printf '{"description":"no title"}' > video.info.json""")]
    [Arguments("")]
    [Arguments(
        """{ printf '{"title":"Huge"}'; head -c 34000000 /dev/zero | tr '\0' ' '; } > video.info.json"""
    )]
    public async Task An_answer_that_makes_no_sense_gives_nothing(string shell)
    {
        using var standIn = new StandInYtDlp();
        standIn.SetScript("info", shell);

        await Assert.That(await standIn.CreateReader().ReadAsync(StandInYtDlp.Id)).IsNull();
        await Assert.That(Directory.Exists(standIn.GetWorkDirectory())).IsFalse();
    }

    /// <summary>Serves what yt-dlp writes, with exit code 0, for a video that does not exist.</summary>
    [Test]
    public async Task A_video_with_neither_description_nor_captions_gives_nothing()
    {
        using var standIn = new StandInYtDlp();
        standIn.ServeInfo("""{"title":"youtube video #aB3_dE-6gH9","description":null}""");

        await Assert.That(await standIn.CreateReader().ReadAsync(StandInYtDlp.Id)).IsNull();
    }

    [Test]
    public async Task A_server_with_no_program_gives_nothing()
    {
        using var standIn = new StandInYtDlp();
        File.Delete(standIn.Program);

        await Assert.That(await standIn.CreateReader().ReadAsync(StandInYtDlp.Id)).IsNull();
    }

    [Test]
    public async Task A_run_over_its_time_gives_nothing_and_the_programs_whole_process_tree_is_stopped()
    {
        using var standIn = new StandInYtDlp();
        standIn.SetScript("info", """sleep 30 & echo $! > "$here/child.pid"; wait""");

        var video = await standIn.CreateReader(TimeSpan.FromSeconds(3)).ReadAsync(StandInYtDlp.Id);

        await Assert.That(video).IsNull();
        await WaitUntilStoppedAsync(standIn);
        await Assert.That(Directory.Exists(standIn.GetWorkDirectory())).IsFalse();
    }

    [Test]
    public async Task A_caller_that_gives_up_stops_the_program()
    {
        using var standIn = new StandInYtDlp();
        standIn.SetScript("info", """sleep 30 & echo $! > "$here/child.pid"; wait""");
        using var gone = new CancellationTokenSource();

        var reading = standIn.CreateReader().ReadAsync(StandInYtDlp.Id, gone.Token);
        await WaitUntilAsync(() => FindChildProcessId(standIn) is not null);
        await gone.CancelAsync();

        await Assert.That(async () => await reading).Throws<OperationCanceledException>();
        await WaitUntilStoppedAsync(standIn);
        await Assert.That(Directory.Exists(standIn.GetWorkDirectory())).IsFalse();
    }

    [Test]
    public async Task No_more_than_two_videos_are_read_at_once()
    {
        using var standIn = new StandInYtDlp();
        standIn.SetScript(
            "info",
            """echo run >> "$here/started"; while [ ! -f "$here/release" ]; do sleep 0.05; done; exit 1"""
        );
        var reader = standIn.CreateReader(TimeSpan.FromSeconds(30));
        int CountStarted() =>
            File.Exists(standIn.GetPath("started"))
                ? File.ReadAllLines(standIn.GetPath("started")).Length
                : 0;

        var reads = Enumerable.Range(0, 3).Select(_ => reader.ReadAsync(StandInYtDlp.Id)).ToArray();
        await WaitUntilAsync(() => CountStarted() >= 2);
        await Task.Delay(500);

        await Assert.That(CountStarted()).IsEqualTo(2);
        await File.WriteAllTextAsync(standIn.GetPath("release"), "");
        await Task.WhenAll(reads);
        await Assert.That(CountStarted()).IsEqualTo(3);
    }

    [Test]
    public async Task The_servers_environment_does_not_reach_the_program()
    {
        System.Environment.SetEnvironmentVariable("KUNGFOOD_TEST_SECRET", "do-not-pass");
        using var standIn = new StandInYtDlp();
        standIn.ServeInfo(BuildInfo());

        await standIn.CreateReader().ReadAsync(StandInYtDlp.Id);

        var environment = standIn.ReadEnvironment("info");
        var directory = standIn.GetWorkDirectory();
        await Assert.That(environment.ContainsKey("KUNGFOOD_TEST_SECRET")).IsFalse();
        // The shell adds the last three itself.
        await Assert
            .That(
                environment.Keys.Except([
                    "PATH",
                    "HOME",
                    "TMPDIR",
                    "TEMP",
                    "TMP",
                    "PWD",
                    "SHLVL",
                    "_",
                    "OLDPWD",
                ])
            )
            .IsEmpty();
        await Assert
            .That(environment["PATH"])
            .IsEqualTo(System.Environment.GetEnvironmentVariable("PATH")!);
        foreach (var name in new[] { "HOME", "TMPDIR", "TEMP", "TMP" })
            await Assert.That(environment[name]).IsEqualTo(directory);
    }

    private static int? FindChildProcessId(StandInYtDlp standIn) =>
        File.Exists(standIn.GetPath("child.pid"))
        && int.TryParse(File.ReadAllText(standIn.GetPath("child.pid")), out var id)
            ? id
            : null;

    private static Task WaitUntilStoppedAsync(StandInYtDlp standIn)
    {
        var id = FindChildProcessId(standIn)
            ?? throw new InvalidOperationException("The run never started.");
        return WaitUntilAsync(() =>
        {
            try
            {
                using var process = Process.GetProcessById(id);
                return process.HasExited;
            }
            catch (ArgumentException)
            {
                return true;
            }
        });
    }

    private static async Task WaitUntilAsync(Func<bool> met)
    {
        var started = Stopwatch.StartNew();
        while (!met())
        {
            if (started.Elapsed > TimeSpan.FromSeconds(10))
                throw new TimeoutException("The condition was never met.");
            await Task.Delay(50);
        }
    }
}
