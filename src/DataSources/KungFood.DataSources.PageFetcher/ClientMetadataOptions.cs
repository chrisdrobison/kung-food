namespace KungFood.DataSources.PageFetcher;

/// <summary>How client metadata documents are fetched, bound from the <c>ClientMetadata</c> section.</summary>
public sealed class ClientMetadataOptions
{
    public const string Section = "ClientMetadata";

    /// <summary>Hosts a self-hoster adds to the ones every server allows, for a client it trusts.</summary>
    public string[] ExtraHosts { get; init; } = [];

    /// <summary>The hosts a client_id may name: Claude's, ChatGPT's and <see cref="ExtraHosts"/>.</summary>
    public IReadOnlyCollection<string> AllowedHosts => ["claude.ai", "chatgpt.com", .. ExtraHosts];

    /// <summary>How long one fetch of a client metadata document may take.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The longest a good document is kept, whatever its headers say.</summary>
    public TimeSpan MaxCache { get; init; } = TimeSpan.FromHours(24);

    /// <summary>How long a good document is kept when its headers say nothing.</summary>
    public TimeSpan DefaultCache { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// For tests only, and only with <c>PageFetcher:AllowLoopbackForTests</c>: the origin of a local server that answers for every
    /// allowed host, after the client_id has passed every check. Never set it for a running system.
    /// </summary>
    public string? LoopbackOriginForTests { get; init; }
}
