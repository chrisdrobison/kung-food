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
        var title = Text(Get(node, "name")) ?? Text(Get(node, "headline"));
        var ingredients = Ingredients(node);
        var steps = new StepSectionsBuilder();
        AddInstructions(Get(node, "recipeInstructions"), steps, 0);
        var sections = steps.Build();
        if (title is null && ingredients.Count == 0 && sections.Count == 0)
            return null;

        return new ExtractedRecipe
        {
            Title = title,
            Ingredients = ingredients,
            StepSections = sections,
            Notes = steps.Notes,
            Keywords = Words(Get(node, "keywords")),
            Categories = Words(Get(node, "recipeCategory")),
            Cuisines = Words(Get(node, "recipeCuisine")),
            Yield = Yield(Get(node, "recipeYield")),
            PrepTime = IsoDuration.Parse(Text(Get(node, "prepTime"))),
            CookTime = IsoDuration.Parse(Text(Get(node, "cookTime"))),
            TotalTime = IsoDuration.Parse(Text(Get(node, "totalTime"))),
            ImageUrl = Image(Get(node, "image"), 0),
            Author = Text(Get(node, "author")),
            SourceUrl = canonical
                ?? PageUrls.Absolute(Text(Get(node, "url")), pageUrl)
                ?? pageUrl.ToString(),
            Description = Text(Get(node, "description")),
            Method = ExtractionSource.JsonLd,
        };
    }

    private JsonElement? Get(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value)
            ? JsonLdNodes.Resolve(value, ids)
            : null;

    private string? Text(JsonElement? value) => Text(value, 0);

    private string? Text(JsonElement? value, int depth)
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
                    .Select(item => Text(item, depth + 1))
                    .FirstOrDefault(item => item is not null);
            case JsonValueKind.Object:
                return Text(Get(element, "name"), depth + 1)
                    ?? Text(Get(element, "@value"), depth + 1);
            default:
                return null;
        }
    }

    private List<string> Words(JsonElement? value)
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
        else if (Text(element) is { } text)
            found.Add(text);
    }

    private IReadOnlyList<string> Ingredients(JsonElement node)
    {
        var lines = new List<string>();
        AddIngredients(Get(node, "recipeIngredient"), lines, 0);
        if (lines.Count == 0)
            AddIngredients(Get(node, "ingredients"), lines, 0);

        return lines;
    }

    private void AddIngredients(JsonElement? value, List<string> lines, int depth)
    {
        if (value is not { } element || depth > MaxDepth)
            return;

        element = JsonLdNodes.Resolve(element, ids);
        if (element.ValueKind == JsonValueKind.String && depth == 0)
            lines.AddRange(TextCleaner.Lines(element.GetString()));
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray())
                AddIngredients(item, lines, depth + 1);
        else if (Text(element) is { } line)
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
                foreach (var line in TextCleaner.Lines(element.GetString()))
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
            if ((Text(Get(node, "text")) ?? Text(Get(node, "name"))) is { } tip)
                steps.Notes.Add(tip);
        }
        else if (JsonLdNodes.IsOfType(node, "HowToSection"))
        {
            steps.BeginSection(Text(Get(node, "name")));
            AddInstructions(Get(node, "itemListElement"), steps, depth + 1);
            steps.EndSection();
        }
        else
        {
            var step = Text(Get(node, "text")) ?? Text(Get(node, "name"));
            if (step is not null)
            {
                steps.Add(step);
                return;
            }

            AddInstructions(Get(node, "itemListElement"), steps, depth + 1);
            AddInstructions(Get(node, "item"), steps, depth + 1);
        }
    }

    private string? Image(JsonElement? value, int depth)
    {
        if (value is not { } element || depth > MaxDepth)
            return null;

        element = JsonLdNodes.Resolve(element, ids);
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return PageUrls.Absolute(element.GetString(), pageUrl);
            case JsonValueKind.Array:
                return element
                    .EnumerateArray()
                    .Select(item => Image(item, depth + 1))
                    .FirstOrDefault(url => url is not null);
            case JsonValueKind.Object:
                return Image(Get(element, "url"), depth + 1)
                    ?? Image(Get(element, "contentUrl"), depth + 1);
            default:
                return null;
        }
    }

    private string? Yield(JsonElement? value)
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
                if (Text(element) is { } text)
                    candidates.Add(text);
                break;
        }
    }
}
