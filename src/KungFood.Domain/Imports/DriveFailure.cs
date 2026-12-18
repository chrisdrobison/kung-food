namespace KungFood.Domain.Imports;

/// <summary>Why a file could not be read from Google Drive.</summary>
public enum DriveFailure
{
    /// <summary>Drive did not accept the token.</summary>
    AccessExpired,

    /// <summary>The file does not exist, is not the app's to open, or its id is not an id.</summary>
    NotFound,

    /// <summary>A Google Sheet, a Slides file, a folder or a shortcut.</summary>
    NotSupported,

    /// <summary>The file is over the byte limit.</summary>
    TooLarge,

    /// <summary>Drive did not answer, answered an error, or took too long.</summary>
    Unavailable,
}
