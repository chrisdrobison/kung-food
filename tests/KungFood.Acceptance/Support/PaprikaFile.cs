using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace KungFood.Acceptance.Support;

/// <summary>An invented Paprika export, built at run time: a zip of gzipped JSON recipes, one with a photo.</summary>
internal static class PaprikaFile
{
    public static byte[] CreateLibraryZip()
    {
        var photo = File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "fixtures", "images", "orientation-1.jpg")
        );
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(zip, "Lentil Soup", ["Soups"], null);
            Add(zip, "Pear Tart", ["Dessert", "Weeknight"], Convert.ToBase64String(photo));
            Add(zip, "Beet Salad", ["Salads"], null);
        }

        return stream.ToArray();
    }

    private static void Add(ZipArchive zip, string name, string[] categories, string? photo)
    {
        var recipe = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["ingredients"] = "2 cups flour\n1 tbsp salt\n3 eggs\n1 cup sugar",
            ["directions"] =
                "Mix everything together.\n\nRest for ten minutes.\n\nCook until done.",
            ["notes"] = "Best the next day.",
            ["servings"] = "6 servings",
            ["prep_time"] = "15 min",
            ["cook_time"] = "40 min",
            ["categories"] = categories,
            ["photo_data"] = photo,
        };
        using var entry = zip.CreateEntry($"{name}.paprikarecipe").Open();
        using var gzip = new GZipStream(entry, CompressionLevel.Optimal);
        gzip.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(recipe)));
    }
}
