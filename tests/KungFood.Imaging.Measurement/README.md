# KungFood.Imaging.Measurement

A console harness that records time and peak memory of `IImageProcessor` per photo, format and size. It is not a test project and the normal test run never starts it. The results of the Phase 0 check are in [ADR 0002](../../doc/decisions/0002-managed-image-processing.md).

## How it measures

Each cell runs in its own child process so memory belongs to one photo. A warm child makes one unmeasured pass (JIT and buffer pools), then reports the median of the timed runs, broken into decode, transform and encode from the adapter's `KungFood.Imaging` meter. A cold child makes one pass and reports the highest working set seen above its starting point, sampled every 2 ms. Settings are the adapter's defaults; override them with environment variables such as `ImageProcessing__AvifEffort=2`.

## Run

Release only; Debug numbers mean nothing. Close other work first. This is not a check, so it has no build target.

```
dotnet build KungFood.slnx --configuration Release
dotnet run --no-build -c Release --project tests/KungFood.Imaging.Measurement -- --runs 3 --output results.md
```

`--extra <path>` adds an input, for example a 50 megapixel photo too large to commit. The fixtures are the photos in [`tests/fixtures/images`](../fixtures/images/SOURCES.md). A run takes several minutes.
