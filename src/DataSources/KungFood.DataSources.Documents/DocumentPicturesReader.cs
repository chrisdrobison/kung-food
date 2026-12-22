using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.Documents;

internal sealed class DocumentPicturesReader : IDocumentPictures
{
    public DocumentPicturesOutcome ReadPictures(byte[] content, ImportFileKind kind)
    {
        try
        {
            if (ImportFileTypes.Detect(content) != kind)
                return DocumentPicturesOutcome.Failed(ImportFailure.Unreadable);

            return kind switch
            {
                ImportFileKind.Pdf => PdfPictures.Of(content),
                ImportFileKind.Docx => DocxPictures.Of(content),
                _ => DocumentPicturesOutcome.Failed(ImportFailure.Unreadable),
            };
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            return DocumentPicturesOutcome.Failed(ImportFailure.Unreadable);
        }
    }
}
