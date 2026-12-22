using KungFood.Domain.Imports;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;

namespace KungFood.DataSources.Documents;

internal static class PdfPictures
{
    public static DocumentPicturesOutcome Read(byte[] content)
    {
        try
        {
            using var document = PdfDocument.Open(
                content,
                new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true }
            );
            return DocumentPicturesOutcome.Found(new DocumentPictures(document.NumberOfPages, []));
        }
        catch (PdfDocumentEncryptedException)
        {
            return DocumentPicturesOutcome.Failed(ImportFailure.PasswordProtected);
        }
    }
}
