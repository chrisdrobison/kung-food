using System.Collections.Concurrent;
using System.Security.Cryptography;
using KungFood.Domain.Images;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The image processor of the use-case system: the real one, with a record of what it was asked and refusals a test may script
/// for a picture of its own. A picture is known by its bytes, so a test uses bytes no other test uses (<c>Pictures.Png</c> with its own seed).
/// </summary>
public sealed class ScriptedImages(IImageProcessor inner) : IImageProcessor
{
    private readonly ConcurrentDictionary<string, PictureScript> _scripts = new();

    public PictureScript Of(byte[] picture) => _scripts.GetOrAdd(KeyOf(picture), _ => new());

    public ImageOutcome<ImageFacts> ReadFacts(ReadOnlySpan<byte> image) =>
        ScriptOf(image).FactsRefusal is { } refusal
            ? ImageOutcome<ImageFacts>.Refused(refusal)
            : inner.ReadFacts(image);

    public ImageOutcome<ImagePreview> ReadPreview(
        ReadOnlySpan<byte> image,
        int maxEdge,
        CancellationToken cancellationToken = default
    ) =>
        ScriptOf(image).PreviewRefusal is { } refusal
            ? ImageOutcome<ImagePreview>.Refused(refusal)
            : inner.ReadPreview(image, maxEdge, cancellationToken);

    public async Task<ImageOutcome<IReadOnlyList<ImageVariant>>> WriteVariantsAsync(
        ReadOnlyMemory<byte> image,
        IReadOnlyList<ImageVariantRequest> requests,
        CancellationToken cancellationToken = default
    )
    {
        var script = ScriptOf(image.Span);
        foreach (var request in requests)
        {
            script.Record(request);
            if (script.VariantTakes != TimeSpan.Zero)
                await Task.Delay(script.VariantTakes, cancellationToken);
        }

        return script.VariantRefusal is { } refusal
            ? ImageOutcome<IReadOnlyList<ImageVariant>>.Refused(refusal)
            : await inner.WriteVariantsAsync(image, requests, cancellationToken);
    }

    private PictureScript ScriptOf(ReadOnlySpan<byte> picture) =>
        _scripts.GetOrAdd(KeyOf(picture), _ => new());

    private static string KeyOf(ReadOnlySpan<byte> picture) =>
        Convert.ToHexString(SHA256.HashData(picture));
}
