# KungFood.DataSources.Imaging

The image processing adapter. It reads the facts of a photo and writes upright, resized AVIF, WebP and JPEG copies, using Meziantou.Framework.Imaging, which is fully managed ([ADR 0002](../../../doc/decisions/0002-managed-image-processing.md)). `BuildImportDraft` calls it to make the upright JPEG a vision model reads from a photo ([ADR 0031](../../../doc/decisions/0031-reading-scans-and-photos-with-a-model.md)).

## References

`Domain` and `Repositories` only. It never references `Application` (`DependencyRules`). No other project may resolve the image library (`The_image_library_is_reached_only_through_the_port`).

## Rules

1. `MeziantouImageProcessor` implements `IImageProcessor`. It is `internal sealed`, registered by `AddKungFoodImaging`, and no library type crosses the port.
2. Refusals are results (`ImageRefusal`), never exceptions: not an image, unsupported, too large, damaged. Cancellation and I/O failures from the caller's stream still throw.
3. Limits are checked before pixels are allocated. Input longer than `MaxInputBytes` is refused, then the header is read and its width, height and pixel count are checked against `MaxEdge` and `MaxPixels`. The library's own limits are set to the same values as a second line.
4. Input is the caller's bytes, read where they lie and never copied. `WriteVariantsAsync` decodes once for every variant it is asked for: at the largest requested edge, made upright and sRGB, then shrunk in place from the largest edge down, encoding each variant as it reaches its size.
5. A variant is upright (EXIF or HEIF rotation applied once), no longer than the requested edge on its longest side and never enlarged, in sRGB with no metadata. A colour profile that is not sRGB, or a CICP description that is not, is converted to sRGB. Only the first frame of an animation is used.
6. A JPEG is decoded at a reduced size when the largest variant asked for is much smaller than the picture (1/2, 1/4 or 1/8, as the library allows); other formats are decoded whole.
7. Stage timings are published as the `KungFood.Imaging` meter (`ImagingMetrics`): decode, transform and encode, in milliseconds.
8. `ReadPreview` decodes a picture at about the requested edge (32 px for a recipe photo's blurhash), upright, as plain RGB bytes with transparency flattened on white; it is the only way pixels leave the adapter.

## Settings

The `ImageProcessing` section, bound to `ImageProcessingOptions`: `MaxInputBytes` (64 MiB), `MaxPixels` (100 million), `MaxEdge` (20,000), `MaxLiveBytes` (1.5 GiB), `AvifEffort` (3), `WebPEffort` (4), `MaxDegreeOfParallelism` (1).

## Where things go

`MeziantouImageProcessor.cs` is the adapter, `ImageProcessingOptions.cs` the settings, `ImagingServices.cs` the registration, `ImagingMetrics.cs` the meter.

## Tests

The shared `ImageProcessorContract` from `KungFood.Testing` runs against this adapter in `tests/KungFood.Imaging.Tests`, which also tests the limits. No Docker.

```
./build.ps1 Test-Imaging
```

To measure time and memory on this machine, in Release:

```
dotnet run -c Release --project tests/KungFood.Imaging.Measurement
```
