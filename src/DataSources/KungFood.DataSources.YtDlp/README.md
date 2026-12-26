# KungFood.DataSources.YtDlp

The YouTube video reader behind `IVideoReader`: it runs the program [yt-dlp](https://github.com/yt-dlp/yt-dlp) found on the PATH and returns the video's title, channel, description, transcript and picture address ([ADR 0164](../../../doc/decisions/0164-youtube-videos-are-read-with-yt-dlp.md)).

## References

`Domain`, `Kitchen` and `Repositories` only. It never references `Application` (`DependencyRules`).

## Rules

1. `YtDlpVideoReader` implements `IVideoReader`. It is `internal sealed`, registered by `AddKungFoodYtDlp`, and returns null for every video it cannot read; it throws only for the caller's own cancellation.
2. There is no setting: yt-dlp on the PATH is on, none is off. The API image has it at `/app/tools/yt-dlp`, last on the PATH ([ADR 0200](../../../doc/decisions/0200-yt-dlp-in-the-api-image.md)). The program name and the time limit are constructor arguments for the tests only.
3. Only the video's id reaches the program, inside an address built here, and arguments are passed as a list, never a command line. Its own configuration, plugins and cache are switched off.
4. The process gets the PATH and a new temporary directory, which is its home and is deleted afterwards. It gets nothing else of the server's environment, which holds secrets.
5. Two runs at once at most. One limit of 40 seconds covers the wait for a turn and both steps; over it, the whole process tree is killed.
6. Two steps: the video's information, then one captions file, chosen by `CaptionLanguage`. A failure of the second leaves the video without a transcript. A video with neither description nor transcript is null: yt-dlp ends well and makes up a title for one that does not exist. No media is downloaded, and a file over 32 MB is not read.
7. The description and the transcript are never logged.
8. To update the image's yt-dlp, change the version and the three hashes in `YtDlpProgram.targets` together: the two executables' from the `SHA2-256SUMS` of its GitHub release, and `THIRD_PARTY_LICENSES.txt` at that tag. `./build.ps1 Test-Compose` checks that it starts.

## Where things go

`YtDlpVideoReader.cs` is the adapter, `YtDlpProcess.cs` runs the program, `YtDlpFiles.cs` reads what it writes, `CaptionLanguage.cs` chooses the captions (a pure function), `YtDlpServices.cs` is the registration, `YtDlpProgram.targets` puts the program in the API image.

## Tests

`tests/KungFood.YtDlp.Tests`, against a shell script that stands in for the program. No Docker, no network, no yt-dlp.

```
./build.ps1 Test-YtDlp
```
