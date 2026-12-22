using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace KungFood.Testing;

/// <summary>Builds Paprika exports from invented recipes: a zip of gzipped JSON <c>*.paprikarecipe</c> entries.</summary>
public static class PaprikaFixtures
{
    /// <summary>The fields of an invented recipe; a test replaces or removes the ones it is about.</summary>
    public static Dictionary<string, object?> CreateRecipeFields(string name, string? photo = null)
    {
        var fields = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["ingredients"] = "2 cups red lentils\n1 tbsp olive oil\n1 onion, diced\nsalt",
            ["directions"] =
                "Rinse the lentils.\n\nSoften the onion in the oil.\n\nSimmer everything for 20 minutes.",
            ["notes"] = "Keeps three days in the fridge.\n\nThickens as it cools.",
            ["description"] = "A plain weeknight soup.",
            ["servings"] = "4 servings",
            ["prep_time"] = "10 min",
            ["cook_time"] = "1 hr 5 min",
            ["total_time"] = "1 hr 15 min",
            ["source"] = "Aunt Mira",
            ["source_url"] = "https://example.com/recipes/lentil-soup",
            ["categories"] = new[] { "Soups", "Weeknight" },
            ["nutritional_info"] = "210 kcal per serving",
            ["rating"] = 4,
            ["created"] = "2024-03-01 10:00:00",
            ["image_url"] = "https://images.example.com/never-fetched.jpg",
        };
        if (photo is not null)
            fields["photo_data"] = photo;
        return fields;
    }

    public static string EncodePhotoData(byte[] picture) => Convert.ToBase64String(picture);

    public static string SerializeToJson(Dictionary<string, object?> fields) =>
        JsonSerializer.Serialize(fields);

    public static byte[] Gzip(byte[] content)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(content);
        return packed.ToArray();
    }

    public static byte[] Gzip(string text) => Gzip(Encoding.UTF8.GetBytes(text));

    /// <summary>A zip holding the named entries, each as given.</summary>
    public static byte[] Zip(params (string Name, byte[] Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, content) in entries)
            {
                using var entry = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
                entry.Write(content);
            }

        return stream.ToArray();
    }

    /// <summary>The entry of a recipe: its gzipped JSON, named for the recipe.</summary>
    public static (string Name, byte[] Content) CreateZipEntry(
        Dictionary<string, object?> fields
    ) => ($"{fields["name"]}.paprikarecipe", Gzip(SerializeToJson(fields)));

    /// <summary>A whole export: one gzipped entry per recipe.</summary>
    public static byte[] CreateLibrary(params Dictionary<string, object?>[] recipes) =>
        Zip([.. recipes.Select(CreateZipEntry)]);

    /// <summary>An export whose entries are the given bytes under the given names, as an export with damaged entries would be.</summary>
    public static byte[] CreateLibraryFromEntries(params (string Name, byte[] Content)[] entries) =>
        Zip(entries);

    /// <summary>An entry that unpacks to far more than any recipe, from a few kilobytes: gzipped spaces.</summary>
    public static (string Name, byte[] Content) CreateBombEntry(string name, long unpackedBytes)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            var chunk = new byte[1 << 20];
            Array.Fill(chunk, (byte)' ');
            for (var written = 0L; written < unpackedBytes; written += chunk.Length)
                gzip.Write(chunk);
        }

        return ($"{name}.paprikarecipe", packed.ToArray());
    }
}
