using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>Reads YouTube videos for imports.</summary>
public interface IVideoReader
{
    /// <summary>
    /// Reads one video's title, channel, description, transcript and picture address. Returns null when there is no program to read
    /// it with, or the program fails, takes too long or gives an answer that cannot be used. Throws only when the caller cancels.
    /// </summary>
    Task<Video?> ReadAsync(string videoId, CancellationToken cancellationToken = default);
}
