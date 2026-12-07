using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Imaging.Tests;

[InheritsTests]
public sealed class MeziantouImageProcessorContract : ImageProcessorContract
{
    protected override IImageProcessor CreateProcessor() => ImagingHost.Processor();

    protected override Raster Decode(byte[] encoded) => MeziantouDecoder.Decode(encoded);
}
