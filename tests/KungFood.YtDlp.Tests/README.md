# KungFood.YtDlp.Tests

Tests of the YouTube video reader ([ADR 0164](../../doc/decisions/0164-youtube-videos-are-read-with-yt-dlp.md)). A `/bin/sh` script stands in for yt-dlp, so the tests need no Docker, no network and no yt-dlp.

## References

`KungFood.DataSources.YtDlp`, whose internals it sees through `InternalsVisibleTo`.

## Rules

1. Never run the real program or reach the network. `StandInYtDlp` records each run's arguments and environment and writes the files the test chose.
2. Choosing the captions is pure and tested directly (`ChoosingCaptions`). Everything else goes through `IVideoReader.ReadAsync`.
3. All text is invented, never a real video's.
4. The stand-in is a shell script, so these tests do not run on Windows.

## Where things go

`ReadingAVideo.cs` covers the two runs, the failures and what reaches the program; `ChoosingCaptions.cs` the choice of language; `StandIn.cs` the script.

## Run

```
./build.ps1 Test-YtDlp
```
