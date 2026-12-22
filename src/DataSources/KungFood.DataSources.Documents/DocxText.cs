using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.Documents;

internal static class DocxText
{
    // What the parts of a Word file may add up to once unzipped, counted from the bytes that come out and not from the sizes the zip declares.
    public const long MaxUnpackedBytes = 40 * 1024 * 1024;

    public static DocumentTextOutcome Read(byte[] content)
    {
        if (!FitsWhenUnpacked(content))
            return DocumentTextOutcome.Failed(ImportFailure.TooLong);

        using var package = WordprocessingDocument.Open(
            new MemoryStream(content, writable: false),
            false,
            new OpenSettings { AutoSave = false, MaxCharactersInPart = 20_000_000 }
        );
        if (package.MainDocumentPart?.Document?.Body is not { } body)
            return DocumentTextOutcome.Failed(ImportFailure.Unreadable);

        var lines = new List<string>();
        Collect(body, lines);
        var text = PlainText.Clean(Tidy(lines));
        if (text.Length > ImportRules.TextMaxLength)
            return DocumentTextOutcome.Failed(ImportFailure.TooLong);

        return text.Length == 0
            ? DocumentTextOutcome.Failed(ImportFailure.NothingReadable)
            : DocumentTextOutcome.Read(text);
    }

    internal static bool FitsWhenUnpacked(byte[] content)
    {
        using var zip = new ZipArchive(
            new MemoryStream(content, writable: false),
            ZipArchiveMode.Read
        );
        var total = 0L;
        var buffer = new byte[81920];
        foreach (var entry in zip.Entries)
        {
            if (entry.Length > MaxUnpackedBytes)
                return false;

            using var stream = entry.Open();
            int read;
            while ((read = stream.Read(buffer)) > 0)
            {
                total += read;
                if (total > MaxUnpackedBytes)
                    return false;
            }
        }

        return true;
    }

    private static void Collect(OpenXmlElement parent, List<string> lines)
    {
        foreach (var child in parent.ChildElements)
        {
            switch (child)
            {
                case Paragraph paragraph:
                    lines.AddRange(ReadParagraphText(paragraph).Split('\n'));
                    break;
                case Table table:
                    foreach (var row in table.Elements<TableRow>())
                        lines.Add(
                            string.Join(
                                '\t',
                                row.Elements<TableCell>().Select(cell => ReadCellText(cell))
                            )
                        );
                    break;
                case SdtBlock block when block.SdtContentBlock is { } inner:
                    Collect(inner, lines);
                    break;
            }
        }
    }

    private static string ReadCellText(TableCell cell) =>
        string.Join(
            ' ',
            cell.Descendants<Paragraph>()
                .Select(paragraph => ReadParagraphText(paragraph).Replace('\n', ' ').Trim())
                .Where(text => text.Length > 0)
        );

    private static string ReadParagraphText(Paragraph paragraph)
    {
        var text = new StringBuilder();
        foreach (var part in paragraph.Descendants())
        {
            switch (part)
            {
                case Text run:
                    text.Append(run.Text);
                    break;
                case TabChar:
                    text.Append('\t');
                    break;
                case Break or CarriageReturn:
                    text.Append('\n');
                    break;
                case NoBreakHyphen:
                    text.Append('-');
                    break;
            }
        }

        return text.ToString();
    }

    private static string Tidy(List<string> lines)
    {
        var kept = new List<string>();
        foreach (var line in lines.Select(line => line.TrimEnd()))
        {
            if (line.Length == 0 && (kept.Count == 0 || kept[^1].Length == 0))
                continue;
            kept.Add(line);
        }

        return string.Join('\n', kept).Trim();
    }
}
