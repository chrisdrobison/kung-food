using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Repositories;

namespace KungFood.Specs.Imports;

// What a file with no text offers a model, scripted per file's bytes. An unscripted file is unreadable.
public sealed class FakeDocumentPictures : IDocumentPictures
{
    private readonly Dictionary<string, DocumentPicturesOutcome> _script = [];

    public void HasPages(byte[] file, int pages) =>
        _script[FakeDocumentText.KeyOf(file)] = DocumentPicturesOutcome.Found(
            new DocumentPictures(pages, [])
        );

    public void HasImages(byte[] file, params string[] names) =>
        _script[FakeDocumentText.KeyOf(file)] = DocumentPicturesOutcome.Found(
            new DocumentPictures(
                0,
                [
                    .. names.Select(name => new ModelAttachment(
                        FakeDocumentText.Png(name),
                        "image/png"
                    )),
                ]
            )
        );

    public void Refuses(byte[] file, ImportFailure failure) =>
        _script[FakeDocumentText.KeyOf(file)] = DocumentPicturesOutcome.Failed(failure);

    public DocumentPicturesOutcome Of(byte[] content, ImportFileKind kind) =>
        _script.GetValueOrDefault(FakeDocumentText.KeyOf(content))
        ?? DocumentPicturesOutcome.Failed(ImportFailure.Unreadable);
}
