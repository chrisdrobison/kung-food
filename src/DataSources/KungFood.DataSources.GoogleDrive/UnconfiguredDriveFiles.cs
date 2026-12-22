using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.GoogleDrive;

internal sealed class UnconfiguredDriveFiles : IDriveFileReader
{
    public Task<DriveFileOutcome> ReadAsync(
        string accessToken,
        string fileId,
        long maxBytes,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(DriveFileOutcome.Failed(DriveFailure.Unavailable));
}
