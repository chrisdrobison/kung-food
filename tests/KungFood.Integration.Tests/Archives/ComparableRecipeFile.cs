using System.Text.Json.Nodes;

namespace KungFood.Integration.Tests.Archives;

/// <summary>A recipe file without what a restore may change: ids, dates, version, photo path.</summary>
internal static class ComparableRecipeFile
{
    public static string StripRestoreChanges(string json)
    {
        var root = JsonNode.Parse(json)!.AsObject();
        foreach (var name in new[] { "datePublished", "dateModified", "image" })
            root.Remove(name);

        var extension = root["kungFood"]!.AsObject();
        extension.Remove("recipeId");
        extension.Remove("version");
        if (extension["provenance"] is JsonObject provenance)
            provenance.Remove("importId");

        var places = new Dictionary<string, int>();
        var lines = extension["ingredientGroups"]!
            .AsArray()
            .SelectMany(g => g!["lines"]!.AsArray())
            .Select(l => l!.AsObject())
            .ToList();
        for (var place = 0; place < lines.Count; place++)
        {
            places[lines[place]["id"]!.GetValue<string>()] = place;
            lines[place].Remove("id");
        }
        foreach (var group in extension["ingredientGroups"]!.AsArray())
            group!.AsObject().Remove("id");

        foreach (var group in extension["stepGroups"]!.AsArray())
        {
            group!.AsObject().Remove("id");
            foreach (var step in group["steps"]!.AsArray())
            {
                step!.AsObject().Remove("id");
                foreach (var link in step["links"]?.AsArray() ?? new JsonArray())
                    link!["lineId"] = places[link["lineId"]!.GetValue<string>()];
            }
        }
        return root.ToJsonString();
    }
}
