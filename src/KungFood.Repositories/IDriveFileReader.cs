using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>Reads a file the member picked in Google Drive, with the member's own token. It never throws for a file it cannot get, and never keeps or logs the token.</summary>
public interface IDriveFileReader
{
    /// <summary>A Google Doc is read as a Word <c>.docx</c> file; any other file is read as it is. A file over <paramref name="maxBytes"/> is <see cref="DriveFailure.TooLarge"/>.</summary>
    Task<DriveFileOutcome> ReadAsync(
        string accessToken,
        string fileId,
        long maxBytes,
        CancellationToken cancellationToken = default
    );
}
