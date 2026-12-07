namespace KungFood.Domain.Images;

/// <summary>
/// How the stored pixels must be turned to show the picture upright, named for the EXIF orientation values 1 to 8:
/// where the first stored row and the first stored column land. <see cref="TopLeft"/> needs no change.
/// </summary>
public enum ImageOrientation
{
    TopLeft = 1,
    TopRight = 2,
    BottomRight = 3,
    BottomLeft = 4,
    LeftTop = 5,
    RightTop = 6,
    RightBottom = 7,
    LeftBottom = 8,
}
