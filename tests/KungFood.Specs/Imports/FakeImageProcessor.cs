using System.Collections.Concurrent;
using KungFood.Domain.Images;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// Writes the input behind a JPEG marker, so a spec can see what was normalised, and remembers what it was asked for.
public sealed class FakeImageProcessor : IImageProcessor
{
    public static readonly byte[] Marker = [0xFF, 0xD8, 0xFF, 0xDB];

    private readonly ConcurrentQueue<ImageVariantRequest> _requests = [];

    public IReadOnlyCollection<ImageVariantRequest> Requests => _requests;

    public bool RefusesEverything { get; set; }

    public Task<ImageOutcome<ImageFacts>> ReadFactsAsync(
        Stream image,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(ImageOutcome<ImageFacts>.Refused(ImageRefusal.NotAnImage));

    public async Task<ImageOutcome<ImageFacts>> WriteVariantAsync(
        Stream image,
        Stream destination,
        ImageVariantRequest request,
        CancellationToken cancellationToken = default
    )
    {
        _requests.Enqueue(request);
        if (RefusesEverything)
            return ImageOutcome<ImageFacts>.Refused(ImageRefusal.Damaged);

        await destination.WriteAsync(Marker, cancellationToken);
        await image.CopyToAsync(destination, cancellationToken);
        return ImageOutcome<ImageFacts>.Succeeded(
            new ImageFacts(ImageFormat.Jpeg, 1, 1, ImageOrientation.TopLeft)
        );
    }
}
