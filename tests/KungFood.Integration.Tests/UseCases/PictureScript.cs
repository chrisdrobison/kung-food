using System.Collections.Concurrent;
using KungFood.Domain.Images;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>What a test scripted for one picture, and the variants the processor was asked to make of it.</summary>
public sealed class PictureScript
{
    private readonly ConcurrentQueue<ImageVariantRequest> _requests = [];

    public IReadOnlyCollection<ImageVariantRequest> Requests => _requests;

    /// <summary>The header of this picture is refused with this reason.</summary>
    public ImageRefusal? FactsRefusal { get; set; }

    /// <summary>The preview of this picture is refused with this reason.</summary>
    public ImageRefusal? PreviewRefusal { get; set; }

    /// <summary>Every variant of this picture is refused with this reason, as a picture that is damaged past its header would be.</summary>
    public ImageRefusal? VariantRefusal { get; set; }

    /// <summary>How long each variant takes. Infinite never finishes until the caller gives up.</summary>
    public TimeSpan VariantTakes { get; set; }

    internal void Record(ImageVariantRequest request) => _requests.Enqueue(request);
}
