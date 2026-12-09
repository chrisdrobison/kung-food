using System.Text;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// A file is "%PDF-" and a name, so it is detected as a PDF; what it holds is whatever the spec scripted for that name.
public sealed class FakeDocumentText : IDocumentText
{
    private readonly Dictionary<string, DocumentTextOutcome> _script = [];

    public static byte[] Pdf(string name) => Encoding.UTF8.GetBytes($"%PDF-1.7 {name}");

    public void Holds(string name, string text) => _script[name] = DocumentTextOutcome.Read(text);

    public void Refuses(string name, ImportFailure failure) =>
        _script[name] = DocumentTextOutcome.Failed(failure);

    public DocumentTextOutcome Read(byte[] content, ImportFileKind kind) =>
        _script.GetValueOrDefault(Encoding.UTF8.GetString(content)["%PDF-1.7 ".Length..])
        ?? DocumentTextOutcome.Failed(ImportFailure.Unreadable);
}
