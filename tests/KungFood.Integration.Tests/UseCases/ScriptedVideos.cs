using System.Collections.Concurrent;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// Answers the use-case system's video reads with the videos a test serves, without a program or a network. A test takes ids no
/// other test has (<see cref="CreateId"/>). Reading an id nothing was served for returns null, as on a server without the program.
/// </summary>
public sealed class ScriptedVideos : IVideoReader
{
    private readonly ConcurrentDictionary<string, Video> _videos = new();
    private readonly ConcurrentDictionary<string, int> _requests = new();

    public string CreateId() => Guid.NewGuid().ToString("N")[..11];

    public void Serve(Video video) => _videos[video.Id] = video;

    public int CountRequests(string id) => _requests.GetValueOrDefault(id);

    public Task<Video?> ReadAsync(string videoId, CancellationToken cancellationToken = default)
    {
        _requests.AddOrUpdate(videoId, 1, (_, n) => n + 1);
        return Task.FromResult(_videos.GetValueOrDefault(videoId));
    }
}
