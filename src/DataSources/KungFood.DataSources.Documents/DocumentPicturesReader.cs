using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.Documents;

internal sealed class DocumentPicturesReader : IDocumentPictureReader
{
    public DocumentPicturesOutcome ReadPictures(byte[] content, ImportFileKind kind)
    {
        try
        {
            if (ImportFileTypes.Detect(content) != kind)
                return DocumentPicturesOutcome.Failed(ImportFailure.Unreadable);

            return kind switch
            {
                ImportFileKind.Pdf => PdfPictures.Read(content),
                ImportFileKind.Docx => DocxPictures.Read(content),
                _ => DocumentPicturesOutcome.Failed(ImportFailure.Unreadable),
            };
        }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            return DocumentPicturesOutcome.Failed(ImportFailure.Unreadable);
        }
    }
}
