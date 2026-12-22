using System.Text.Json;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.RecipePages;

/// <summary>Reads the parts of a schema.org Recipe node, tolerating each shape a page may give them in.</summary>
internal sealed class JsonLdRecipeMapper(
    IReadOnlyDictionary<string, JsonElement> ids,
    Uri pageUrl,
    string? canonical
)
{
    private const int MaxDepth = 32;

    public ExtractedRecipe? Map(JsonElement node)
    {
        var title = ReadText(ResolveProperty(node, "name"))
            ?? ReadText(ResolveProperty(node, "headline"));
        var ingredients = ReadIngredients(node);
        var steps = new StepSectionsBuilder();
        AddInstructions(ResolveProperty(node, "recipeInstructions"), steps, 0);
        var sections = steps.Build();
        if (title is null && ingredients.Count == 0 && sections.Count == 0)
            return null;

        return new ExtractedRecipe
        {
            Title = title,
            Ingredients = ingredients,
            StepSections = sections,
            Notes = steps.Notes,
            Keywords = ReadWords(ResolveProperty(node, "keywords")),
            Categories = ReadWords(ResolveProperty(node, "recipeCategory")),
            Cuisines = ReadWords(ResolveProperty(node, "recipeCuisine")),
            Yield = ReadYield(ResolveProperty(node, "recipeYield")),
            PrepTime = IsoDuration.Parse(ReadText(ResolveProperty(node, "prepTime"))),
            CookTime = IsoDuration.Parse(ReadText(ResolveProperty(node, "cookTime"))),
            TotalTime = IsoDuration.Parse(ReadText(ResolveProperty(node, "totalTime"))),
            ImageUrl = ReadImage(ResolveProperty(node, "image"), 0),
            Author = ReadText(ResolveProperty(node, "author")),
            SourceUrl = canonical
                ?? PageUrls.ResolveAbsolute(ReadText(ResolveProperty(node, "url")), pageUrl)
                ?? pageUrl.ToString(),
            Description = ReadText(ResolveProperty(node, "description")),
            Method = ExtractionSource.JsonLd,
        };
    }

    private JsonElement? ResolveProperty(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value)
            ? JsonLdNodes.Resolve(value, ids)
            : null;

    private string? ReadText(JsonElement? value) => ReadText(value, 0);

    private string? ReadText(JsonElement? value, int depth)
    {
        if (value is not { } element || depth > MaxDepth)
            return null;

        element = JsonLdNodes.Resolve(element, ids);
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                var text = TextCleaner.Clean(element.GetString());
                return text.Length == 0 ? null : text;
            case JsonValueKind.Array:
                return element
                    .EnumerateArray()
                    .Select(item => ReadText(item, depth + 1))
                    .FirstOrDefault(item => item is not null);
            case JsonValueKind.Object:
                return ReadText(ResolveProperty(element, "name"), depth + 1)
                    ?? ReadText(ResolveProperty(element, "@value"), depth + 1);
            default:
                return null;
        }
    }

    private List<string> ReadWords(JsonElement? value)
    {
        var found = new List<string>();
        CollectWords(value, found, 0);
        return found;
    }

    private void CollectWords(JsonElement? value, List<string> found, int depth)
    {
        if (value is not { } element || depth > MaxDepth)
            return;

        element = JsonLdNodes.Resolve(element, ids);
        if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
                CollectWords(item, found, depth + 1);
        else if (ReadText(element) is { } text)
            found.Add(text);
    }

    private IReadOnlyList<string> ReadIngredients(JsonElement node)
    {
        var lines = new List<string>();
        AddIngredients(ResolveProperty(node, "recipeIngredient"), lines, 0);
        if (lines.Count == 0)
            AddIngredients(ResolveProperty(node, "ingredients"), lines, 0);

        return lines;
    }

    private void AddIngredients(JsonElement? value, List<string> lines, int depth)
    {
        if (value is not { } element || depth > MaxDepth)
            return;

        element = JsonLdNodes.Resolve(element, ids);
        if (element.ValueKind == JsonValueKind.String && depth == 0)
            lines.AddRange(TextCleaner.CleanLines(element.GetString()));
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
                AddIngredients(item, lines, depth + 1);
        else if (ReadText(element) is { } line)
            lines.Add(line);
    }

    private void AddInstructions(JsonElement? value, StepSectionsBuilder steps, int depth)
    {
        if (value is not { } element || depth > MaxDepth)
            return;

        element = JsonLdNodes.Resolve(element, ids);
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                foreach (var line in TextCleaner.CleanLines(element.GetString()))
                    steps.Add(line);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    AddInstructions(item, steps, depth + 1);
                break;
            case JsonValueKind.Object:
                AddInstructionNode(element, steps, depth);
                break;
        }
    }

    private void AddInstructionNode(JsonElement node, StepSectionsBuilder steps, int depth)
    {
        if (JsonLdNodes.IsOfType(node, "HowToTip"))
        {
            if (
                (
                    ReadText(ResolveProperty(node, "text"))
                    ?? ReadText(ResolveProperty(node, "name"))
                ) is
                { } tip
            )
                steps.Notes.Add(tip);
        }
        else if (JsonLdNodes.IsOfType(node, "HowToSection"))
        {
            steps.BeginSection(ReadText(ResolveProperty(node, "name")));
            AddInstructions(ResolveProperty(node, "itemListElement"), steps, depth + 1);
            steps.EndSection();
        }
        else
        {
            var step = ReadText(ResolveProperty(node, "text"))
                ?? ReadText(ResolveProperty(node, "name"));
            if (step is not null)
            {
                steps.Add(step);
                return;
            }

            AddInstructions(ResolveProperty(node, "itemListElement"), steps, depth + 1);
            AddInstructions(ResolveProperty(node, "item"), steps, depth + 1);
        }
    }

    private string? ReadImage(JsonElement? value, int depth)
    {
        if (value is not { } element || depth > MaxDepth)
            return null;

        element = JsonLdNodes.Resolve(element, ids);
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return PageUrls.ResolveAbsolute(element.GetString(), pageUrl);
            case JsonValueKind.Array:
                return element
                    .EnumerateArray()
                    .Select(item => ReadImage(item, depth + 1))
                    .FirstOrDefault(url => url is not null);
            case JsonValueKind.Object:
                return ReadImage(ResolveProperty(element, "url"), depth + 1)
                    ?? ReadImage(ResolveProperty(element, "contentUrl"), depth + 1);
            default:
                return null;
        }
    }

    private string? ReadYield(JsonElement? value)
    {
        var candidates = new List<string>();
        CollectYield(value, candidates, 0);

        return candidates.OrderByDescending(candidate => candidate.Length).FirstOrDefault();
    }

    private void CollectYield(JsonElement? value, List<string> candidates, int depth)
    {
        if (value is not { } element || depth > MaxDepth)
            return;

        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                candidates.Add(element.GetRawText());
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectYield(item, candidates, depth + 1);
                break;
            default:
                if (ReadText(element) is { } text)
                    candidates.Add(text);
                break;
        }
    }
}
