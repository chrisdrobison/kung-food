# KungFood.Imaging.Tests

Tests of the image processing adapter against real photos and hostile files. No Docker, no network; it reads the photos in [`tests/fixtures/images`](../fixtures/images/SOURCES.md).

## References

`KungFood.DataSources.Imaging` and `KungFood.Testing`. It also names the image library directly, as an independent decoder for the pictures the adapter writes (`MeziantouDecoder`); the adapter's own colour and orientation handling is not used to check itself.

## Rules

1. The shared `ImageProcessorContract` runs against the adapter (`MeziantouImageProcessorContract`). A second adapter, such as NetVips, passes the same contract with its own `CreateProcessor` and `Decode`.
2. Assert pixels, not only sizes. A variant is compared with its source through the mean colour of a 4 by 4 grid, so a missed or wrong rotation fails and lossy coding does not.
3. Anything specific to this adapter's settings (the byte, pixel and edge limits, cancellation) is in `ImageLimits`.
4. Hostile inputs are built at run time, never committed (`HostileImages` in `KungFood.Testing`).

## Where things go

`MeziantouImageProcessorContract.cs` inherits the contract, `ImageLimits.cs` tests the options, `ImagingHost.cs` builds the processor the way a host does, with settings overridden.

`MakingRecipePhotoVariants.cs` makes every planned width in AVIF and WebP from a sideways HEIC portrait (all upright) and from a JPEG with an injected GPS segment (no variant carries it), and checks a small photo is not enlarged. The contract also covers `ReadPreviewAsync`.

## Run

```
dotnet test --project tests/KungFood.Imaging.Tests
```
