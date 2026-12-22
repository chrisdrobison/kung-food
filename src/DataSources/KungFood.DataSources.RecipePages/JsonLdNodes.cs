using System.Text.Json;

namespace KungFood.DataSources.RecipePages;

/// <summary>Reads the linked-data conventions of a JSON-LD tree: <c>@type</c>, and nodes that point at others by <c>@id</c>.</summary>
internal static class JsonLdNodes
{
    private static readonly string[] SchemaPrefixes =
    [
        "https://schema.org/",
        "http://schema.org/",
        "https://www.schema.org/",
        "http://www.schema.org/",
        "schema:",
    ];

    /// <summary>Every object that has an <c>@id</c> and says more than that, so a reference to it can be followed.</summary>
    public static IReadOnlyDictionary<string, JsonElement> IndexById(JsonElement root)
    {
        var ids = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        Collect(root, ids, 0);
        return ids;
    }

    /// <summary>The node a bare <c>{"@id": ...}</c> reference points at, else the element itself.</summary>
    public static JsonElement Resolve(
        JsonElement element,
        IReadOnlyDictionary<string, JsonElement> ids
    )
    {
        for (var hop = 0; hop < 3; hop++)
        {
            if (
                element.ValueKind != JsonValueKind.Object
                || !element.TryGetProperty("@id", out var id)
                || id.ValueKind != JsonValueKind.String
                || element.EnumerateObject().Skip(1).Any()
                || !ids.TryGetValue(id.GetString()!, out var target)
            )
                return element;

            element = target;
        }

        return element;
    }

    public static bool IsOfType(JsonElement node, string type) =>
        ListTypes(node).Any(name => string.Equals(name, type, StringComparison.OrdinalIgnoreCase));

    public static IEnumerable<string> ListTypes(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty("@type", out var types))
            yield break;

        if (types.ValueKind == JsonValueKind.String)
            yield return GetLocalName(types.GetString()!);
        else if (types.ValueKind == JsonValueKind.Array)
            foreach (var type in types.EnumerateArray())
                if (type.ValueKind == JsonValueKind.String)
                    yield return GetLocalName(type.GetString()!);
    }

    private static string GetLocalName(string type)
    {
        type = type.Trim();
        foreach (var prefix in SchemaPrefixes)
            if (type.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return type[prefix.Length..];

        return type;
    }

    private static void Collect(JsonElement element, Dictionary<string, JsonElement> ids, int depth)
    {
        if (depth > 64)
            return;

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                Collect(item, ids, depth + 1);
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (
                element.TryGetProperty("@id", out var id)
                && id.ValueKind == JsonValueKind.String
                && element.EnumerateObject().Skip(1).Any()
            )
                ids.TryAdd(id.GetString()!, element);

            foreach (var property in element.EnumerateObject())
                Collect(property.Value, ids, depth + 1);
        }
    }
}
