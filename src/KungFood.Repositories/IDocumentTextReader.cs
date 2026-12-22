using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>
/// Takes the text out of an uploaded PDF or Word file, one printed line or paragraph to a line. It does no I/O, reads nothing but the bytes
/// it is given, and never throws: a file it cannot read is a failure (no text layer, unreadable, password protected or too long).
/// </summary>
public interface IDocumentTextReader
{
    DocumentTextOutcome Read(byte[] content, ImportFileKind kind);
}
