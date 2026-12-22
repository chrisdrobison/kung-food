using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Packaging;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;

namespace KungFood.DataSources.Documents;

internal static class DocxPictures
{
    /// <summary>The pictures of the body in the order they appear, read from the parts the document points to. Nothing outside the file is loaded.</summary>
    public static DocumentPicturesOutcome Read(byte[] content)
    {
        if (!DocxText.FitsWhenUnpacked(content))
            return DocumentPicturesOutcome.Failed(ImportFailure.TooLong);

        using var package = WordprocessingDocument.Open(
            new MemoryStream(content, writable: false),
            false,
            new OpenSettings { AutoSave = false, MaxCharactersInPart = 20_000_000 }
        );
        if (package.MainDocumentPart is not { Document.Body: { } body } main)
            return DocumentPicturesOutcome.Failed(ImportFailure.Unreadable);

        var images = new List<ModelAttachment>();
        foreach (var id in ListRelationshipIds(body))
        {
            if (main.GetPartById(id) is not ImagePart image)
                continue;

            using var stream = image.GetStream();
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            images.Add(new ModelAttachment(bytes.ToArray(), image.ContentType));
        }

        return images.Count == 0
            ? DocumentPicturesOutcome.Failed(ImportFailure.NothingReadable)
            : DocumentPicturesOutcome.Found(new DocumentPictures(0, images));
    }

    private static IEnumerable<string> ListRelationshipIds(OpenXmlElement body)
    {
        foreach (var element in body.Descendants())
        {
            switch (element)
            {
                case Blip { Embed.Value: { Length: > 0 } embed }:
                    yield return embed;
                    break;
                case DocumentFormat.OpenXml.Vml.ImageData
                {
                    RelationshipId.Value: { Length: > 0 } id
                }:
                    yield return id;
                    break;
            }
        }
    }
}
