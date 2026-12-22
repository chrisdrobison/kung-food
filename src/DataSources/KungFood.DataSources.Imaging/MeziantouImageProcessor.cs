using System.Diagnostics;
using KungFood.Domain.Images;
using KungFood.Repositories;
using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;
using Meziantou.Framework.Imaging.Metadata;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.Imaging;

/// <summary>
/// Image processing with Meziantou.Framework.Imaging, which is fully managed. Input over the byte limit is refused, the
/// header is read and checked against the pixel and edge limits, and only then are pixels decoded, once per call.
/// </summary>
internal sealed class MeziantouImageProcessor : IImageProcessor
{
    private readonly ImageProcessingOptions _options;
    private readonly ILogger<MeziantouImageProcessor> _logger;
    private readonly ImageConfiguration _configuration;

    public MeziantouImageProcessor(
        ImageProcessingOptions options,
        ILogger<MeziantouImageProcessor> logger
    )
    {
        _options = options;
        _logger = logger;
        _configuration = new ImageConfiguration
        {
            MaxDegreeOfParallelism = options.MaxDegreeOfParallelism,
            Limits = new ImageResourceLimits
            {
                MaxWidth = options.MaxEdge,
                MaxHeight = options.MaxEdge,
                MaxFramePixels = options.MaxPixels,
                MaxTotalPixels = options.MaxPixels,
                MaxEncodedBytes = options.MaxInputBytes,
                MaxLiveAllocationBytes = options.MaxLiveBytes,
            },
        };
    }

    public ImageOutcome<ImageFacts> ReadFacts(ReadOnlySpan<byte> image)
    {
        try
        {
            var identified = Identify(image);
            return identified.IsRefused
                ? ImageOutcome<ImageFacts>.Refused(identified.Refusal.Value)
                : ImageOutcome<ImageFacts>.Succeeded(ToImageFacts(identified.Value));
        }
        catch (Exception exception) when (IsRefusable(exception))
        {
            return ImageOutcome<ImageFacts>.Refused(Refuse(exception));
        }
    }

    public ImageOutcome<ImagePreview> ReadPreview(
        ReadOnlySpan<byte> image,
        int maxEdge,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var identified = Identify(image);
            if (identified.IsRefused)
                return ImageOutcome<ImagePreview>.Refused(identified.Refusal.Value);

            using var picture = Decode(image, identified.Value, maxEdge, cancellationToken);
            TurnUpright(picture, maxEdge, cancellationToken);

            using var flat = picture.CloneAs<Rgb24>(
                new PixelConversionOptions { BackgroundColor = Colors.White }
            );
            var rgb = new byte[flat.Width * flat.Height * 3];
            flat.Frames[0].CopyPixelBytesTo(rgb, 0);

            return ImageOutcome<ImagePreview>.Succeeded(
                new ImagePreview(flat.Width, flat.Height, rgb)
            );
        }
        catch (Exception exception) when (IsRefusable(exception))
        {
            return ImageOutcome<ImagePreview>.Refused(Refuse(exception));
        }
    }

    public async Task<ImageOutcome<IReadOnlyList<ImageVariant>>> WriteVariantsAsync(
        ReadOnlyMemory<byte> image,
        IReadOnlyList<ImageVariantRequest> requests,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requests.Count == 0)
            return ImageOutcome<IReadOnlyList<ImageVariant>>.Succeeded([]);

        try
        {
            var identified = Identify(image.Span);
            if (identified.IsRefused)
                return ImageOutcome<IReadOnlyList<ImageVariant>>.Refused(identified.Refusal.Value);

            var input = new KeyValuePair<string, object?>(
                "input",
                identified.Value.Format.ToString()
            );
            var largest = requests.Max(r => r.MaxEdge);

            var clock = Stopwatch.StartNew();
            using var picture = Decode(image.Span, identified.Value, largest, cancellationToken);
            ImagingMetrics.Decode.Record(clock.Elapsed.TotalMilliseconds, input);

            clock.Restart();
            TurnUpright(picture, largest, cancellationToken);
            ImagingMetrics.Transform.Record(clock.Elapsed.TotalMilliseconds, input);

            var made = new ImageVariant[requests.Count];
            foreach (
                var index in Enumerable
                    .Range(0, requests.Count)
                    .OrderByDescending(i => requests[i].MaxEdge)
            )
            {
                var request = requests[index];
                var tags = new KeyValuePair<string, object?>[]
                {
                    input,
                    new("variant", request.Format.ToString()),
                };

                clock.Restart();
                if (Shrink(picture, request.MaxEdge, cancellationToken))
                    ImagingMetrics.Transform.Record(clock.Elapsed.TotalMilliseconds, tags);

                clock.Restart();
                using var encoded = new MemoryStream();
                await picture.SaveAsync(encoded, CreateEncoder(request), cancellationToken);
                ImagingMetrics.Encode.Record(clock.Elapsed.TotalMilliseconds, tags);

                made[index] = new ImageVariant(
                    new ImageFacts(
                        request.Format switch
                        {
                            ImageVariantFormat.Avif => Domain.Images.ImageFormat.Avif,
                            ImageVariantFormat.Jpeg => Domain.Images.ImageFormat.Jpeg,
                            _ => Domain.Images.ImageFormat.WebP,
                        },
                        picture.Width,
                        picture.Height,
                        ImageOrientation.TopLeft
                    ),
                    encoded.ToArray()
                );
            }

            return ImageOutcome<IReadOnlyList<ImageVariant>>.Succeeded(made);
        }
        catch (Exception exception) when (IsRefusable(exception))
        {
            return ImageOutcome<IReadOnlyList<ImageVariant>>.Refused(Refuse(exception));
        }
    }

    private ImageOutcome<ImageInfo> Identify(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > _options.MaxInputBytes)
            return ImageOutcome<ImageInfo>.Refused(ImageRefusal.TooLarge);

        var info = Image.Identify(
            bytes,
            new ImageIdentifyOptions
            {
                Mode = ImageIdentifyMode.Header,
                Configuration = _configuration,
            }
        );

        if (info.Format == Meziantou.Framework.Imaging.ImageFormat.Unknown)
            return ImageOutcome<ImageInfo>.Refused(ImageRefusal.NotAnImage);

        if (MapFormat(info.Format) is null)
            return ImageOutcome<ImageInfo>.Refused(ImageRefusal.Unsupported);

        if (
            info.Width > _options.MaxEdge
            || info.Height > _options.MaxEdge
            || (long)info.Width * info.Height > _options.MaxPixels
        )
            return ImageOutcome<ImageInfo>.Refused(ImageRefusal.TooLarge);

        return ImageOutcome<ImageInfo>.Succeeded(info);
    }

    private Image Decode(
        ReadOnlySpan<byte> bytes,
        ImageInfo info,
        int maxEdge,
        CancellationToken cancellationToken
    ) =>
        Image.Load(
            bytes,
            new ImageDecodeOptions
            {
                Configuration = _configuration,
                FrameLimit = 1,
                TargetSize = CalculateDecodeSize(info, maxEdge),
            },
            cancellationToken
        );

    private static Size? CalculateDecodeSize(ImageInfo info, int maxEdge)
    {
        var longest = Math.Max(info.Width, info.Height);
        if (longest <= maxEdge)
            return null;

        var scale = (double)maxEdge / longest;
        return new Size(
            Math.Max(1, (int)Math.Ceiling(info.Width * scale)),
            Math.Max(1, (int)Math.Ceiling(info.Height * scale))
        );
    }

    private static void TurnUpright(Image picture, int maxEdge, CancellationToken cancellationToken)
    {
        picture.AutoOrient();
        Shrink(picture, maxEdge, cancellationToken);

        var grayscale = picture.PixelFormat is PixelFormat.Gray8 or PixelFormat.Gray16;
        picture.ConvertColorProfile(
            grayscale ? IccProfile.SrgbGray : IccProfile.Srgb,
            new IccColorTransformOptions
            {
                ToneMapping = new HdrToneMappingOptions
                {
                    Operator = HdrToneMappingOperator.Bt2390,
                },
            }
        );
        picture.Metadata.IccProfile = null;
    }

    private static bool Shrink(Image picture, int maxEdge, CancellationToken cancellationToken)
    {
        if (Math.Max(picture.Width, picture.Height) <= maxEdge)
            return false;

        picture.Resize(
            new ResizeOptions(maxEdge, maxEdge)
            {
                Mode = ResizeMode.Contain,
                AllowUpscaling = false,
            },
            cancellationToken
        );
        return true;
    }

    private ImageEncoder CreateEncoder(ImageVariantRequest request) =>
        request.Format switch
        {
            ImageVariantFormat.Avif => new AvifEncoder
            {
                Compression = AvifCompression.Lossy,
                Quality = request.Quality,
                Effort = _options.AvifEffort,
                AllowBitDepthReduction = true,
                MetadataHandling = MetadataHandling.Strip,
            },
            ImageVariantFormat.Jpeg => new JpegEncoder
            {
                Quality = request.Quality,
                MetadataHandling = MetadataHandling.Strip,
            },
            _ => new WebPEncoder
            {
                Compression = WebPCompression.Lossy,
                Quality = request.Quality,
                Effort = _options.WebPEffort,
                AllowBitDepthReduction = true,
                MetadataHandling = MetadataHandling.Strip,
            },
        };

    private static ImageFacts ToImageFacts(ImageInfo info) =>
        new(
            MapFormat(info.Format)!.Value,
            info.Width,
            info.Height,
            Enum.IsDefined(info.Metadata.Orientation)
                ? (ImageOrientation)(int)info.Metadata.Orientation
                : ImageOrientation.TopLeft
        );

    private static Domain.Images.ImageFormat? MapFormat(
        Meziantou.Framework.Imaging.ImageFormat format
    ) =>
        format switch
        {
            Meziantou.Framework.Imaging.ImageFormat.Jpeg => Domain.Images.ImageFormat.Jpeg,
            Meziantou.Framework.Imaging.ImageFormat.Png => Domain.Images.ImageFormat.Png,
            Meziantou.Framework.Imaging.ImageFormat.Gif => Domain.Images.ImageFormat.Gif,
            Meziantou.Framework.Imaging.ImageFormat.WebP => Domain.Images.ImageFormat.WebP,
            Meziantou.Framework.Imaging.ImageFormat.Avif => Domain.Images.ImageFormat.Avif,
            Meziantou.Framework.Imaging.ImageFormat.Heic => Domain.Images.ImageFormat.Heic,
            _ => null,
        };

    private static bool IsRefusable(Exception exception) =>
        exception is not (OperationCanceledException or IOException or OutOfMemoryException);

    private ImageRefusal Refuse(Exception exception)
    {
        switch (exception)
        {
            case UnknownImageFormatException:
                return ImageRefusal.NotAnImage;
            case UnsupportedImageFeatureException:
                return ImageRefusal.Unsupported;
            case ImageResourceLimitException:
                return ImageRefusal.TooLarge;
            case InvalidImageContentException:
                return ImageRefusal.Damaged;
            default:
                _logger.LogWarning(
                    exception,
                    "Image processing failed unexpectedly; the input is treated as damaged."
                );
                return ImageRefusal.Damaged;
        }
    }
}
