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

    public async Task<ImageOutcome<ImageFacts>> ReadFactsAsync(
        Stream image,
        CancellationToken cancellationToken = default
    )
    {
        var (bytes, script) = await Open(image, cancellationToken);
        return script.FactsRefusal is { } refusal
            ? ImageOutcome<ImageFacts>.Refused(refusal)
            : await inner.ReadFactsAsync(new MemoryStream(bytes), cancellationToken);
    }

    public async Task<ImageOutcome<ImagePreview>> ReadPreviewAsync(
        Stream image,
        int maxEdge,
        CancellationToken cancellationToken = default
    )
    {
        var (bytes, script) = await Open(image, cancellationToken);
        return script.PreviewRefusal is { } refusal
            ? ImageOutcome<ImagePreview>.Refused(refusal)
            : await inner.ReadPreviewAsync(new MemoryStream(bytes), maxEdge, cancellationToken);
    }

    public async Task<ImageOutcome<ImageFacts>> WriteVariantAsync(
        Stream image,
        Stream destination,
        ImageVariantRequest request,
        CancellationToken cancellationToken = default
    )
    {
        var (bytes, script) = await Open(image, cancellationToken);
        script.Record(request);
        if (script.VariantTakes != TimeSpan.Zero)
            await Task.Delay(script.VariantTakes, cancellationToken);
        return script.VariantRefusal is { } refusal
            ? ImageOutcome<ImageFacts>.Refused(refusal)
            : await inner.WriteVariantAsync(
                new MemoryStream(bytes),
                destination,
                request,
                cancellationToken
            );
    }

    private async Task<(byte[] Bytes, PictureScript Script)> Open(
        Stream image,
        CancellationToken cancellationToken
    )
    {
        using var copy = new MemoryStream();
        await image.CopyToAsync(copy, cancellationToken);
        var bytes = copy.ToArray();
        return (bytes, _scripts.GetOrAdd(KeyOf(bytes), _ => new()));
    }

    private static string KeyOf(byte[] picture) => Convert.ToHexString(SHA256.HashData(picture));
}
