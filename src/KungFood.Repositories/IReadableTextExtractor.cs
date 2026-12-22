namespace KungFood.Repositories;

/// <summary>
/// Reads the text a person would see on a page, or the description of its video when there is almost none. Never throws; empty when there
/// is neither.
/// </summary>
public interface IReadableTextExtractor
{
    string ExtractText(string html);
}
