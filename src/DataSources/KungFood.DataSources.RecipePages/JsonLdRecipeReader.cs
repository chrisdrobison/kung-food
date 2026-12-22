using System.Text.Json;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.RecipePages;

/// <summary>Finds the first recipe in the JSON-LD blocks of a page. A block that is not valid JSON is skipped.</summary>
internal static class JsonLdRecipeReader
{
    private const int MaxBlockLength = 4_000_000;
    private const int MaxDepth = 32;

    private static readonly JsonDocumentOptions Options = new()
    {
        MaxDepth = 64,
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly string[] Wrappers = ["@graph", "mainEntity", "mainEntityOfPage"];

    public static ExtractedRecipe? Read(IEnumerable<string> blocks, Uri pageUrl, string? canonical)
    {
        foreach (var block in blocks)
        {
            using var document = Parse(block);
            if (document is null)
                continue;

            var ids = JsonLdNodes.IndexById(document.RootElement);
            var mapper = new JsonLdRecipeMapper(ids, pageUrl, canonical);
            foreach (var node in Recipes(document.RootElement, ids, 0))
            {
                var recipe = mapper.Map(node);
                if (recipe is not null)
                    return recipe;
            }
        }

        return null;
    }

    private static JsonDocument? Parse(string block)
    {
        var text = block.Trim().TrimStart('﻿').Trim();
        if (text.Length == 0 || text.Length > MaxBlockLength)
            return null;

        try
        {
            return JsonDocument.Parse(text, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<JsonElement> Recipes(
        JsonElement element,
        IReadOnlyDictionary<string, JsonElement> ids,
        int depth
    )
    {
        if (depth > MaxDepth)
            yield break;

        element = JsonLdNodes.Resolve(element, ids);
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            foreach (var found in Recipes(item, ids, depth + 1))
                yield return found;
        }
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (JsonLdNodes.IsOfType(element, "Recipe"))
            {
                yield return element;
                yield break;
            }

            foreach (var wrapper in Wrappers)
            {
                if (!element.TryGetProperty(wrapper, out var inner))
                    continue;
                foreach (var found in Recipes(inner, ids, depth + 1))
                    yield return found;
            }
        }
    }
}
