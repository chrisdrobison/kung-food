using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.Documents;

internal sealed class DocumentTextReader : IDocumentTextReader
{
    public DocumentTextOutcome Read(byte[] content, ImportFileKind kind)
    {
        try
        {
            if (kind == ImportFileKind.Paprika || ImportFileTypes.Detect(content) != kind)
                return DocumentTextOutcome.Failed(ImportFailure.Unreadable);

            return kind == ImportFileKind.Pdf ? PdfText.Read(content) : DocxText.Read(content);
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            return DocumentTextOutcome.Failed(ImportFailure.Unreadable);
        }
    }
}
