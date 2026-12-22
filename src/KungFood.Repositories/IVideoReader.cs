using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>
/// Reads one YouTube video for an import. Null when it cannot: no program to read with, a failure, too long or an answer
/// that makes no sense. It throws only for the caller's own cancellation.
/// </summary>
public interface IVideoReader
{
    Task<Video?> ReadAsync(string videoId, CancellationToken cancellationToken = default);
}
