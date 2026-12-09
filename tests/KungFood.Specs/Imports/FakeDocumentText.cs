using System.Security.Cryptography;
using System.Text;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// A file is "%PDF-" and a name, so it is detected as a PDF; what it holds is whatever the spec scripted for those bytes.
public sealed class FakeDocumentText : IDocumentText
{
    private readonly Dictionary<string, DocumentTextOutcome> _script = [];

    public static byte[] Pdf(string name) => Encoding.UTF8.GetBytes($"%PDF-1.7 {name}");

    /// <summary>Bytes detected as a JPEG, which no spec reads as text.</summary>
    public static byte[] Jpeg(string name) =>
        [0xFF, 0xD8, 0xFF, 0xE0, .. Encoding.UTF8.GetBytes(name)];

    public static byte[] Png(string name) =>
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Encoding.UTF8.GetBytes(name)];

    public static string KeyOf(byte[] content) => Convert.ToHexString(SHA256.HashData(content));

    public void Holds(string name, string text) => Holds(Pdf(name), text);

    public void Holds(byte[] file, string text) =>
        _script[KeyOf(file)] = DocumentTextOutcome.Read(text);

    public void Refuses(string name, ImportFailure failure) => Refuses(Pdf(name), failure);

    public void Refuses(byte[] file, ImportFailure failure) =>
        _script[KeyOf(file)] = DocumentTextOutcome.Failed(failure);

    public DocumentTextOutcome Read(byte[] content, ImportFileKind kind) =>
        _script.GetValueOrDefault(KeyOf(content))
        ?? DocumentTextOutcome.Failed(ImportFailure.Unreadable);
}
