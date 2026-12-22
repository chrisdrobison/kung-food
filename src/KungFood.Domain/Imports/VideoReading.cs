namespace KungFood.Domain.Imports;

/// <summary>What an import takes from a video: the facts it states itself, and the text a model reads the recipe from.</summary>
public static class VideoReading
{
    public static ExtractedRecipe ToExtracted(Video video) =>
        new()
        {
            Title = video.Title,
            Author = video.Channel,
            ImageUrl = video.ImageUrl,
            SourceUrl = YouTubeAddress.PageOf(video.Id).AbsoluteUri,
            Method = ExtractedMethod.PageText,
        };

    public static string TextOf(Video video) =>
        ReadableText.Cut(
            string.Join(
                '\n',
                new[] { video.Title, video.Description, video.Transcript }.Where(part =>
                    !string.IsNullOrWhiteSpace(part)
                )
            )
        );
}
