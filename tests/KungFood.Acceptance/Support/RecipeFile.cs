using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace KungFood.Acceptance.Support;

/// <summary>An invented recipe as a PDF with a text layer, built at run time.</summary>
internal static class RecipeFile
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
    public static byte[] ScannedPdf()
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(595, 842);
        return builder.Build();
    }

    public static byte[] LentilStewPdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(595, 842);
        for (var i = 0; i < Lines.Length; i++)
            page.AddText(Lines[i], 12, new PdfPoint(50, 780 - (i * 20)), font);

        return builder.Build();
    }
}
