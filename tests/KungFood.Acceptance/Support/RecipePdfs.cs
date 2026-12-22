using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace KungFood.Acceptance.Support;

/// <summary>An invented recipe as a PDF with a text layer, built at run time.</summary>
internal static class RecipePdfs
{
    private static readonly string[] Lines =
    [
        "Smoky Lentil Stew",
        "Ingredients",
        "1 1/2 cups brown lentils, rinsed",
        "2 tbsp olive oil",
        "Method",
        "1. Heat the oil in a pot.",
        "2. Add the lentils and simmer for 25 minutes.",
    ];

    /// <summary>A PDF with a page and nothing printed on it, as a scan with no text layer would be.</summary>
    public static byte[] CreateScannedPdf()
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(595, 842);
        return builder.Build();
    }

    public static byte[] CreateLentilStewPdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(595, 842);
        for (var i = 0; i < Lines.Length; i++)
            page.AddText(Lines[i], 12, new PdfPoint(50, 780 - (i * 20)), font);

        return builder.Build();
    }

    /// <summary>A PDF with a text layer holding three invented recipes one after the other.</summary>
    public static byte[] CreateCookbookPdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(595, 842);
        var lines = new[] { "Lentil Soup", "Pear Tart", "Beet Salad" }.SelectMany(title =>
            (string[])
                [
                    title,
                    "Ingredients",
                    "2 cups flour",
                    "1 tbsp salt",
                    "3 eggs",
                    "Method",
                    "1. Mix everything together.",
                    "2. Cook until done.",
                ]
        );
        var y = 800;
        foreach (var line in lines)
        {
            page.AddText(line, 12, new PdfPoint(50, y), font);
            y -= 20;
        }

        return builder.Build();
    }
}
