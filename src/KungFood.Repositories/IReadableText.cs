namespace KungFood.Repositories;

/// <summary>
/// The text a person would see on a page, for a model to read. It works on the HTML it is handed and does no I/O. It never throws
/// for any text, and returns an empty string when nothing is visible. The result is at most <c>ReadableText.MaxCharacters</c> long.
/// </summary>
public interface IReadableText
{
    string Of(string html);
}
