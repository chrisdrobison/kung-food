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

    // What every file reads as. Null, the default, refuses every file as not an image.
    public ImageFacts? Facts { get; set; }

    public ImageRefusal? FactsRefusal { get; set; }

    public ImageRefusal? PreviewRefusal { get; set; }

    // How long every variant takes to write. Infinite never finishes until the caller gives up.
    public TimeSpan VariantTakes { get; set; }

    public Task<ImageOutcome<ImageFacts>> ReadFactsAsync(
        Stream image,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            FactsRefusal is { } refusal ? ImageOutcome<ImageFacts>.Refused(refusal)
            : Facts is { } facts ? ImageOutcome<ImageFacts>.Succeeded(facts)
            : ImageOutcome<ImageFacts>.Refused(ImageRefusal.NotAnImage)
        );

    public Task<ImageOutcome<ImagePreview>> ReadPreviewAsync(
        Stream image,
        int maxEdge,
        CancellationToken cancellationToken = default
    ) =>
        Task.FromResult(
            PreviewRefusal is { } refusal
                ? ImageOutcome<ImagePreview>.Refused(refusal)
                : ImageOutcome<ImagePreview>.Succeeded(
                    new ImagePreview(2, 2, [.. Enumerable.Repeat((byte)128, 12)])
                )
        );

    public async Task<ImageOutcome<ImageFacts>> WriteVariantAsync(
        Stream image,
        Stream destination,
        ImageVariantRequest request,
        CancellationToken cancellationToken = default
    )
    {
        _requests.Enqueue(request);
        if (VariantTakes != TimeSpan.Zero)
            await Task.Delay(VariantTakes, cancellationToken);
        if (RefusesEverything)
            return ImageOutcome<ImageFacts>.Refused(ImageRefusal.Damaged);

        await destination.WriteAsync(Marker, cancellationToken);
        await image.CopyToAsync(destination, cancellationToken);
        if (Facts is not { } shown)
            return ImageOutcome<ImageFacts>.Succeeded(
                new ImageFacts(ImageFormat.Jpeg, 1, 1, ImageOrientation.TopLeft)
            );

        var scale = Math.Min(
            1.0,
            (double)request.MaxEdge / Math.Max(shown.DisplayWidth, shown.DisplayHeight)
        );
        return ImageOutcome<ImageFacts>.Succeeded(
            new ImageFacts(
                ImageFormat.Jpeg,
                (int)Math.Round(shown.DisplayWidth * scale),
                (int)Math.Round(shown.DisplayHeight * scale),
                ImageOrientation.TopLeft
            )
        );
    }
}
