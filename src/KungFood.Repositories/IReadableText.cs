namespace KungFood.Repositories;

/// <summary>
/// The text a person would see on a page, or its long description when it shows almost nothing, for a model to read. It works on the HTML it is handed and does no I/O. It never throws
/// for any text, and returns an empty string when there is neither. The result is at most <c>ReadableText.MaxCharacters</c> long.
/// </summary>
public interface IReadableText
{
    string Of(string html);
}
