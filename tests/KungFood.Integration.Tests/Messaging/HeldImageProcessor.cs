using KungFood.Domain.Images;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Messaging;

// Writes one byte for every variant, or, when held, starts the first variant and never finishes it.
internal sealed class HeldImageProcessor(bool held) : IImageProcessor
{
    private readonly TaskCompletionSource _started = new(
        TaskCreationOptions.RunContinuationsAsynchronously
    );

    public Task Started => _started.Task;

    public Task<ImageOutcome<ImageFacts>> ReadFactsAsync(
        Stream image,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(ImageOutcome<ImageFacts>.Succeeded(Facts));

    public Task<ImageOutcome<ImagePreview>> ReadPreviewAsync(
        Stream image,
        int maxEdge,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(ImageOutcome<ImagePreview>.Succeeded(new ImagePreview(1, 1, new byte[3])));

    public async Task<ImageOutcome<ImageFacts>> WriteVariantAsync(
        Stream image,
        Stream destination,
        ImageVariantRequest request,
        CancellationToken cancellationToken = default
    )
    {
        _started.TrySetResult();
        if (held)
            await Task.Delay(Timeout.Infinite, cancellationToken);

        destination.WriteByte(1);
        return ImageOutcome<ImageFacts>.Succeeded(Facts);
    }

    private static ImageFacts Facts => new(ImageFormat.Jpeg, 400, 300, ImageOrientation.TopLeft);
}
