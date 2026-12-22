using System.IO.Compression;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace KungFood.Testing;

/// <summary>Invented recipe files built at run time, so no real document is ever committed.</summary>
public static class DocumentFixtures
{
    public static readonly string[] StewLines =
    [
        "Smoky Lentil Stew",
        "Ingredients",
        "1 1/2 cups brown lentils, rinsed",
        "2 tbsp olive oil",
        "Method",
        "1. Heat the oil in a pot.",
        "2. Add the lentils and simmer for 25 minutes.",
    ];

    /// <summary>A PDF whose pages each hold the given lines, one printed line to a line.</summary>
    public static byte[] CreatePdf(params string[][] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var lines in pages)
        {
            var page = builder.AddPage(595, 842);
            for (var i = 0; i < lines.Length; i++)
                page.AddText(lines[i], 12, new PdfPoint(50, 780 - (i * 20)), font);
        }

        return builder.Build();
    }

    public static byte[] CreateStewPdf() => CreatePdf(StewLines);

    /// <summary>A PDF of pages with nothing printed on them, as a scan with no text layer would be. Each call makes different bytes (a fresh page width), so no two tests share a file.</summary>
    public static byte[] CreateScannedPdf(int pages = 1)
    {
        var builder = new PdfDocumentBuilder();
        var width = 595 + Random.Shared.NextDouble();
        for (var i = 0; i < pages; i++)
            builder.AddPage(width, 842);
        return builder.Build();
    }

    public static byte[] CreateCorruptPdf() =>
        Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj << /Broken\n");

    /// <summary>A PDF whose security handler wants a password the empty one is not.</summary>
    public static byte[] CreatePasswordProtectedPdf()
    {
        var o = new string('A', 64);
        var pdf = new StringBuilder();
        pdf.Append("%PDF-1.4\n");
        pdf.Append("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        pdf.Append("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");
        pdf.Append("3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>\nendobj\n");
        pdf.Append($"4 0 obj\n<< /Filter /Standard /V 1 /R 2 /P -4 /O <{o}> /U <{o}> >>\nendobj\n");
        pdf.Append(
            "trailer\n<< /Root 1 0 R /Size 5 /Encrypt 4 0 R /ID [<00112233445566778899AABBCCDDEEFF> <00112233445566778899AABBCCDDEEFF>] >>\n%%EOF\n"
        );
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    public static byte[] CreateStewDocx() =>
        CreateDocx(
            CreateHeading("Smoky Lentil Stew"),
            CreateHeading("Ingredients"),
            CreateListItem("1 1/2 cups brown lentils, rinsed"),
            CreateListItem("2 tbsp olive oil"),
            CreateHeading("Method"),
            CreateParagraph("Heat the oil in a pot."),
            CreateParagraph("Add the lentils and simmer for 25 minutes."),
            CreateTable(["Salt", "1 tsp"], ["Pepper", "1/2 tsp"])
        );

    public static byte[] CreateDocx(params OpenXmlElement[] body) => CreateDocx(true, body);

    public static byte[] CreateDocx(bool withHeader, params OpenXmlElement[] body)
    {
        using var stream = new MemoryStream();
        using (
            var document = WordprocessingDocument.Create(
                stream,
                WordprocessingDocumentType.Document
            )
        )
        {
            var main = document.AddMainDocumentPart();
            var section = new SectionProperties();
            if (withHeader)
            {
                var header = main.AddNewPart<HeaderPart>();
                header.Header = new Header(CreateParagraph("HEADER TEXT THAT IS NOT THE RECIPE"));
                section.Append(
                    new HeaderReference
                    {
                        Type = HeaderFooterValues.Default,
                        Id = main.GetIdOfPart(header),
                    }
                );
            }

            main.Document = new Document(new Body([.. body, section]));
        }

        return stream.ToArray();
    }

    /// <summary>A Word file whose body is one picture per paragraph, in the order given, with a picture in its header that is not part of the body.</summary>
    public static byte[] CreateDocxOfPictures(params byte[][] pictures)
    {
        using var stream = new MemoryStream();
        using (
            var document = WordprocessingDocument.Create(
                stream,
                WordprocessingDocumentType.Document
            )
        )
        {
            var main = document.AddMainDocumentPart();
            var paragraphs = new List<OpenXmlElement>();
            foreach (var picture in pictures)
            {
                var part = main.AddImagePart(ImagePartType.Png);
                using (var bytes = new MemoryStream(picture))
                    part.FeedData(bytes);
                paragraphs.Add(
                    new Paragraph(
                        new Run(
                            new DocumentFormat.OpenXml.Wordprocessing.Drawing(
                                new DocumentFormat.OpenXml.Drawing.Wordprocessing.Inline(
                                    new DocumentFormat.OpenXml.Drawing.Graphic(
                                        new DocumentFormat.OpenXml.Drawing.GraphicData(
                                            new DocumentFormat.OpenXml.Drawing.Pictures.Picture(
                                                new DocumentFormat.OpenXml.Drawing.Pictures.BlipFill(
                                                    new DocumentFormat.OpenXml.Drawing.Blip
                                                    {
                                                        Embed = main.GetIdOfPart(part),
                                                    }
                                                )
                                            )
                                        )
                                    )
                                )
                            )
                        )
                    )
                );
            }

            var header = main.AddNewPart<HeaderPart>();
            var logo = header.AddImagePart(ImagePartType.Png);
            using (var bytes = new MemoryStream([0x89, 0x50, 0x4E, 0x47, 0x4C, 0x4F, 0x47, 0x4F]))
                logo.FeedData(bytes);
            header.Header = new Header(
                new Paragraph(
                    new Run(
                        new DocumentFormat.OpenXml.Drawing.Blip { Embed = header.GetIdOfPart(logo) }
                    )
                )
            );
            var section = new SectionProperties(
                new HeaderReference
                {
                    Type = HeaderFooterValues.Default,
                    Id = main.GetIdOfPart(header),
                }
            );
            main.Document = new Document(new Body([.. paragraphs, section]));
        }

        return stream.ToArray();
    }

    public static Paragraph CreateParagraph(string text) => new(new Run(new Text(text)));

    public static Paragraph CreateHeading(string text) =>
        new(
            new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }),
            new Run(new Text(text))
        );

    public static Paragraph CreateListItem(string text) =>
        new(
            new ParagraphProperties(
                new NumberingProperties(
                    new NumberingLevelReference { Val = 0 },
                    new NumberingId { Val = 1 }
                )
            ),
            new Run(new Text(text))
        );

    public static Table CreateTable(params string[][] rows) =>
        new(
            rows.Select(row => new TableRow(
                row.Select(cell => new TableCell(CreateParagraph(cell)))
            ))
        );

    /// <summary>A zip that looks like a Word file and unpacks to far more than any recipe, in a few kilobytes.</summary>
    public static byte[] CreateDocxBomb(long unpackedBytes)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(zip, "[Content_Types].xml", new MemoryStream("<Types/>"u8.ToArray()));
            using var entry = zip.CreateEntry("word/document.xml", CompressionLevel.SmallestSize)
                .Open();
            var chunk = new byte[1 << 20];
            Array.Fill(chunk, (byte)' ');
            for (var written = 0L; written < unpackedBytes; written += chunk.Length)
                entry.Write(chunk);
        }

        return stream.ToArray();
    }

    /// <summary>A zip with the parts of a Word file and the given number of extra empty entries.</summary>
    public static byte[] CreateDocxWithEntries(int extra)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(zip, "[Content_Types].xml", new MemoryStream("<Types/>"u8.ToArray()));
            Write(zip, "word/document.xml", new MemoryStream("<w:document/>"u8.ToArray()));
            for (var i = 0; i < extra; i++)
                zip.CreateEntry($"extra/{i}.txt");
        }

        return stream.ToArray();
    }

    public static byte[] CreatePlainZip()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            Write(zip, "notes.txt", new MemoryStream("hello"u8.ToArray()));

        return stream.ToArray();
    }

    /// <summary>The first bytes of a Word 97-2003 file, which is not a zip.</summary>
    public static byte[] CreateLegacyDoc() =>
        [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0, 0, 0, 0, 0, 0, 0];

    private static void Write(ZipArchive zip, string name, Stream content)
    {
        using var entry = zip.CreateEntry(name).Open();
        content.CopyTo(entry);
    }
}
