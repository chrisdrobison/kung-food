using System.Diagnostics;
using KungFood.Domain.Images;
using KungFood.Repositories;
using Meziantou.Framework.Imaging;
using Meziantou.Framework.Imaging.Formats;
using Meziantou.Framework.Imaging.Metadata;
using Microsoft.Extensions.Logging;

namespace KungFood.DataSources.Imaging;

/// <summary>
/// Image processing with Meziantou.Framework.Imaging, which is fully managed. Input is buffered up to the byte limit, the
/// header is read and checked against the pixel and edge limits, and only then are pixels decoded.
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

    public async Task<ImageOutcome<ImageFacts>> ReadFactsAsync(
        Stream image,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var buffered = await BufferAsync(image, cancellationToken);
            if (buffered.IsRefused)
                return ImageOutcome<ImageFacts>.Refused(buffered.Refusal.Value);

            var identified = Identify(buffered.Value);
            return identified.IsRefused
                ? ImageOutcome<ImageFacts>.Refused(identified.Refusal.Value)
                : ImageOutcome<ImageFacts>.Succeeded(FactsOf(identified.Value));
        }
        catch (Exception exception) when (IsRefusable(exception))
        {
            return ImageOutcome<ImageFacts>.Refused(Refuse(exception));
        }
    }

    public async Task<ImageOutcome<ImagePreview>> ReadPreviewAsync(
        Stream image,
        int maxEdge,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var buffered = await BufferAsync(image, cancellationToken);
            if (buffered.IsRefused)
                return ImageOutcome<ImagePreview>.Refused(buffered.Refusal.Value);

            var identified = Identify(buffered.Value);
            if (identified.IsRefused)
                return ImageOutcome<ImagePreview>.Refused(identified.Refusal.Value);

            using var picture = await Image.LoadAsync(
                buffered.Value,
                new ImageDecodeOptions
                {
                    Configuration = _configuration,
                    FrameLimit = 1,
                    TargetSize = DecodeTarget(identified.Value, maxEdge),
                },
                cancellationToken
            );
            Upright(picture, maxEdge, cancellationToken);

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

    public async Task<ImageOutcome<ImageFacts>> WriteVariantAsync(
        Stream image,
        Stream destination,
        ImageVariantRequest request,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            var buffered = await BufferAsync(image, cancellationToken);
            if (buffered.IsRefused)
                return ImageOutcome<ImageFacts>.Refused(buffered.Refusal.Value);

            var identified = Identify(buffered.Value);
            if (identified.IsRefused)
                return ImageOutcome<ImageFacts>.Refused(identified.Refusal.Value);

            var variant = request.Format.ToString();
            var tags = new KeyValuePair<string, object?>[]
            {
                new("input", identified.Value.Format.ToString()),
                new("variant", variant),
            };

            var clock = Stopwatch.StartNew();
            using var picture = await Image.LoadAsync(
                buffered.Value,
                new ImageDecodeOptions
                {
                    Configuration = _configuration,
                    FrameLimit = 1,
                    TargetSize = DecodeTarget(identified.Value, request.MaxEdge),
                },
                cancellationToken
            );
            ImagingMetrics.Decode.Record(clock.Elapsed.TotalMilliseconds, tags);

            clock.Restart();
            Upright(picture, request.MaxEdge, cancellationToken);
            ImagingMetrics.Transform.Record(clock.Elapsed.TotalMilliseconds, tags);

            clock.Restart();
            using var encoded = new MemoryStream();
            await picture.SaveAsync(encoded, EncoderFor(request), cancellationToken);
            ImagingMetrics.Encode.Record(clock.Elapsed.TotalMilliseconds, tags);

            encoded.Position = 0;
            await encoded.CopyToAsync(destination, cancellationToken);

            return ImageOutcome<ImageFacts>.Succeeded(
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
                )
            );
        }
        catch (Exception exception) when (IsRefusable(exception))
        {
            return ImageOutcome<ImageFacts>.Refused(Refuse(exception));
        }
    }

    private async Task<ImageOutcome<MemoryStream>> BufferAsync(
        Stream image,
        CancellationToken cancellationToken
    )
    {
        if (image.CanSeek && image.Length - image.Position > _options.MaxInputBytes)
            return ImageOutcome<MemoryStream>.Refused(ImageRefusal.TooLarge);

        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await image.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > _options.MaxInputBytes)
            {
                await buffer.DisposeAsync();
                return ImageOutcome<MemoryStream>.Refused(ImageRefusal.TooLarge);
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        return ImageOutcome<MemoryStream>.Succeeded(buffer);
    }

    private ImageOutcome<ImageInfo> Identify(MemoryStream bytes)
    {
        var info = Image.Identify(
            bytes,
            new ImageIdentifyOptions
            {
                Mode = ImageIdentifyMode.Header,
                Configuration = _configuration,
            }
        );
        bytes.Position = 0;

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

    private static Size? DecodeTarget(ImageInfo info, int maxEdge)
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

    private static void Upright(Image picture, int maxEdge, CancellationToken cancellationToken)
    {
        picture.AutoOrient();

        if (Math.Max(picture.Width, picture.Height) > maxEdge)
        {
            picture.Resize(
                new ResizeOptions(maxEdge, maxEdge)
                {
                    Mode = ResizeMode.Contain,
                    AllowUpscaling = false,
                },
                cancellationToken
            );
        }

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

    private ImageEncoder EncoderFor(ImageVariantRequest request) =>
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

    private static ImageFacts FactsOf(ImageInfo info) =>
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
