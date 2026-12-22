namespace KungFood.Repositories;

/// <summary>
/// The text a person would see on a page, for a model to read; when it shows almost nothing, the title and description of the video in its YouTube data, else its long description. It works on the HTML it is handed and does no I/O. It never throws
/// for any text, and returns an empty string when there is neither. The result is at most <c>ReadableText.MaxCharacters</c> long.
/// </summary>
public interface IReadableText
{
    string Of(string html);
}
