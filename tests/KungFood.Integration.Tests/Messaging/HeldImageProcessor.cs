using KungFood.Domain.Images;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Messaging;

// Makes a one-byte variant for every request, or, when held, starts the first call and never finishes it.
internal sealed class HeldImageProcessor(bool held) : IImageProcessor
{
    private readonly TaskCompletionSource _started = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    public Task Started => _started.Task;

    public ImageOutcome<ImageFacts> ReadFacts(ReadOnlySpan<byte> image) =>
        ImageOutcome<ImageFacts>.Succeeded(Facts);

    public ImageOutcome<ImagePreview> ReadPreview(
        ReadOnlySpan<byte> image,
        int maxEdge,
        CancellationToken cancellationToken = default
    ) => ImageOutcome<ImagePreview>.Succeeded(new ImagePreview(1, 1, new byte[3]));

    public async Task<ImageOutcome<IReadOnlyList<ImageVariant>>> WriteVariantsAsync(
        ReadOnlyMemory<byte> image,
        IReadOnlyList<ImageVariantRequest> requests,
        CancellationToken cancellationToken = default
    )
    {
        _started.TrySetResult();
        if (held)
            await Task.Delay(Timeout.Infinite, cancellationToken);

        return ImageOutcome<IReadOnlyList<ImageVariant>>.Succeeded([
            .. requests.Select(_ => new ImageVariant(Facts, [1])),
        ]);
    }

    private static ImageFacts Facts => new(ImageFormat.Jpeg, 400, 300, ImageOrientation.TopLeft);
}
