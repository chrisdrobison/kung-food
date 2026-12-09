using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// The text a page "shows" is the page's own text, so a spec writes the page as the text it wants the model to see.
public sealed class FakeReadableText : IReadableText
{
    public string Of(string html) => html;
}
