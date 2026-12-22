namespace KungFood.Domain.Imports;

/// <summary>Turns a video into what an import works from.</summary>
public static class VideoReading
{
    /// <summary>Creates a recipe with the video's title, channel, picture and address, and no ingredients or steps.</summary>
    public static ExtractedRecipe CreateExtractedRecipe(Video video) =>
        new()
        {
            Title = video.Title,
            Author = video.Channel,
            ImageUrl = video.ImageUrl,
            SourceUrl = YouTubeAddress.BuildWatchUrl(video.Id).AbsoluteUri,
            Method = ExtractionSource.PageText,
        };

    /// <summary>
    /// Joins the title, description and transcript into the text a model reads the recipe from, cut to the longest text a model is
    /// sent.
    /// </summary>
    public static string BuildText(Video video) =>
        ReadableText.Cut(
            string.Join(
                '\n',
                new[] { video.Title, video.Description, video.Transcript }.Where(part =>
                    !string.IsNullOrWhiteSpace(part)
                )
            )
        );
}
