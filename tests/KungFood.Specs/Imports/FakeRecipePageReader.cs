using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// Answers from a script by the page's address and remembers the text and address of every page it was handed.
public sealed class FakeRecipePageReader : IRecipePageReader
{
    private readonly object _gate = new();
    private readonly Dictionary<Uri, ExtractedRecipe> _script = [];
    private readonly List<(string Html, Uri PageUrl)> _reads = [];

    public IReadOnlyList<(string Html, Uri PageUrl)> Reads
    {
        get
        {
            lock (_gate)
                return [.. _reads];
        }
    }

    public void Serve(Uri pageUrl, ExtractedRecipe recipe)
    {
        lock (_gate)
            _script[pageUrl] = recipe;
    }

    public ExtractedRecipe? Read(string html, Uri pageUrl)
    {
        lock (_gate)
        {
            _reads.Add((html, pageUrl));
            return _script.GetValueOrDefault(pageUrl);
        }
    }
}
