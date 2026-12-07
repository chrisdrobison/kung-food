namespace KungFood.Domain.Images;

/// <summary>Why an image was not read or written. Each is an answer, not a fault: the caller decides what to tell the person.</summary>
public enum ImageRefusal
{
    /// <summary>The bytes are not a picture in any format we recognise.</summary>
    NotAnImage,

    /// <summary>A picture, but in a format or with a feature we do not handle, such as TIFF or a CMYK JPEG.</summary>
    Unsupported,

    /// <summary>Over a limit on input bytes, pixels or edge length. Nothing was decoded.</summary>
    TooLarge,

    /// <summary>Recognised, but the data is truncated or malformed.</summary>
    Damaged,
}
