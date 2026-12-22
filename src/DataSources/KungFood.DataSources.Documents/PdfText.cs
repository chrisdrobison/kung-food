using System.Text;
using KungFood.Domain.Imports;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Exceptions;

namespace KungFood.DataSources.Documents;

internal static class PdfText
{
    public const int MaxPages = 50;

    public static DocumentTextOutcome Read(byte[] content)
    {
        PdfDocument document;
        try
        {
            document = PdfDocument.Open(
                content,
                new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true }
            );
        }
        catch (PdfDocumentEncryptedException)
        {
            return DocumentTextOutcome.Failed(ImportFailure.PasswordProtected);
        }

        using (document)
        {
            if (document.NumberOfPages > MaxPages)
                return DocumentTextOutcome.Failed(ImportFailure.TooLong);

            var text = new StringBuilder();
            var hasLetters = false;
            foreach (var page in document.GetPages())
            {
                hasLetters |= page.Letters.Count > 0;
                foreach (var line in ReadLines(page))
                {
                    text.Append(PlainText.Clean(line)).Append('\n');
                    if (text.Length > ImportRules.TextMaxLength + 1)
                        return DocumentTextOutcome.Failed(ImportFailure.TooLong);
                }
            }

            var result = text.ToString().Trim();
            if (!hasLetters || result.Length == 0)
                return DocumentTextOutcome.Failed(ImportFailure.NoTextLayer);

            return result.Length > ImportRules.TextMaxLength
                ? DocumentTextOutcome.Failed(ImportFailure.TooLong)
                : DocumentTextOutcome.Read(result);
        }
    }

    /// <summary>Joins words sharing a baseline band into lines, left to right, top to bottom.</summary>
    private static IEnumerable<string> ReadLines(Page page)
    {
        var lines = new List<(double Y, double Height, List<Word> Words)>();
        foreach (
            var word in page.GetWords()
                .Where(word => word.Text.Trim().Length > 0)
                .OrderByDescending(word => word.BoundingBox.Centroid.Y)
        )
        {
            var y = word.BoundingBox.Centroid.Y;
            var height = Math.Max(word.BoundingBox.Height, 1);
            if (
                lines.Count > 0
                && lines[^1] is var line
                && Math.Abs(y - line.Y) <= Math.Min(height, line.Height) / 2
            )
                line.Words.Add(word);
            else
                lines.Add((y, height, [word]));
        }

        return lines.Select(line =>
            string.Join(
                ' ',
                line.Words.OrderBy(word => word.BoundingBox.Left).Select(word => word.Text)
            )
        );
    }
}
