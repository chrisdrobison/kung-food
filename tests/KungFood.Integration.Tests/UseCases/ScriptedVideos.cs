using System.Collections.Concurrent;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The video reader of the use-case system: no program and no network. Videos are keyed by id and a test takes ids nobody else
/// has (<see cref="NewId"/>). An id nothing was served for cannot be read, as on a server without the program.
/// </summary>
public sealed class ScriptedVideos : IVideoReader
{
    private readonly ConcurrentDictionary<string, Video> _videos = new();
    private readonly ConcurrentDictionary<string, int> _requests = new();

    public string NewId() => Guid.NewGuid().ToString("N")[..11];

    public void Serve(Video video) => _videos[video.Id] = video;

    public int Requests(string id) => _requests.GetValueOrDefault(id);

    public Task<Video?> ReadAsync(string videoId, CancellationToken cancellationToken = default)
    {
        _requests.AddOrUpdate(videoId, 1, (_, n) => n + 1);
        return Task.FromResult(_videos.GetValueOrDefault(videoId));
    }
}
