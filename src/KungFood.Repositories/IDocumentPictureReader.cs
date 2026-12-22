using KungFood.Domain.Imports;

namespace KungFood.Repositories;

/// <summary>
/// Finds what a PDF or Word file with no text can offer a model: the number of pages of a PDF, the pictures of a Word file in
/// document order. It does no I/O and never throws: a file it cannot read is a failure.
/// </summary>
public interface IDocumentPictureReader
{
    DocumentPicturesOutcome ReadPictures(byte[] content, ImportFileKind kind);
}
