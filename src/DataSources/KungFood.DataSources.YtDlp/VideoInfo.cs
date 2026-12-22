namespace KungFood.DataSources.YtDlp;

/// <summary>What is taken from the information file yt-dlp writes.</summary>
internal sealed record VideoInfo(
    string Title,
    string? Channel,
    string Description,
    string? ImageUrl,
    string? Language,
    IReadOnlyList<string> WrittenCaptions,
    IReadOnlyList<string> AutomaticCaptions
);
