using AngleSharp.Dom;
using KungFood.Domain.Imports;

namespace KungFood.DataSources.RecipePages;

/// <summary>Reads the first schema.org Recipe item of a page by the microdata rules.</summary>
internal static class MicrodataRecipeReader
{
    public static ExtractedRecipe? Read(IDocument document, Uri pageUrl, string? canonical)
    {
        var scope = document
            .QuerySelectorAll("[itemscope][itemtype]")
            .FirstOrDefault(element => IsType(element, "Recipe"));
        if (scope is null)
            return null;

        var props = ListProperties(scope);
        var title = ReadText(props, "name");
        var ingredients = ReadIngredients(props);
        var steps = new StepSectionsBuilder();
        foreach (var element in SelectElements(props, "recipeInstructions"))
            AddInstruction(element, steps, 0);
        var sections = steps.Build();
        if (sections.Count == 0)
            sections = ReadMicroformatInstructions(scope);
        if (title is null && ingredients.Count == 0 && sections.Count == 0)
            return null;

        return new ExtractedRecipe
        {
            Title = title,
            Ingredients = ingredients,
            StepSections = sections,
            Yield = SelectElements(props, "recipeYield")
                .Select(element => Clean(ReadValue(element)))
                .Where(text => text.Length > 0)
                .OrderByDescending(text => text.Length)
                .FirstOrDefault(),
            Keywords = ReadWords(props, "keywords"),
            Categories = ReadWords(props, "recipeCategory"),
            Cuisines = ReadWords(props, "recipeCuisine"),
            PrepTime = ReadDuration(props, "prepTime"),
            CookTime = ReadDuration(props, "cookTime"),
            TotalTime = ReadDuration(props, "totalTime"),
            ImageUrl = SelectElements(props, "image")
                .Select(element => ReadImage(element, pageUrl))
                .FirstOrDefault(url => url is not null),
            Author = SelectElements(props, "author")
                .Select(ReadAuthor)
                .FirstOrDefault(name => name is not null),
            SourceUrl = canonical
                ?? PageUrls.ResolveAbsolute(
                    SelectElements(props, "url")
                        .Select(ReadUrlAttribute)
                        .FirstOrDefault(url => url is not null),
                    pageUrl
                )
                ?? pageUrl.ToString(),
            Description = ReadText(props, "description"),
            Method = ExtractionSource.Microdata,
        };
    }

    private static List<string> ReadWords(
        IReadOnlyList<(string Name, IElement Element)> props,
        string name
    ) =>
        [
            .. SelectElements(props, name)
                .Select(element => Clean(ReadValue(element)))
                .Where(text => text.Length > 0),
        ];

    /// <summary>Reads Jetpack directions, which are marked only by the h-recipe class.</summary>
    private static IReadOnlyList<ExtractedStepSection> ReadMicroformatInstructions(
        IElement scope
    ) =>
        scope.QuerySelector(".e-instructions, .instructions") is { } directions
        && TextCleaner.CleanLines(directions.InnerHtml) is { Count: > 0 } steps
            ? [new ExtractedStepSection(null, steps)]
            : [];

    private static bool IsType(IElement element, string type) =>
        (element.GetAttribute("itemtype") ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Any(token =>
                token
                    .TrimEnd('/')
                    .EndsWith("schema.org/" + type, StringComparison.OrdinalIgnoreCase)
            );

    private static IReadOnlyList<(string Name, IElement Element)> ListProperties(IElement scope)
    {
        var found = new List<(string, IElement)>();
        var pending = new Stack<IElement>(scope.Children.Reverse());
        while (pending.Count > 0)
        {
            var element = pending.Pop();
            foreach (
                var name in (element.GetAttribute("itemprop") ?? "").Split(
                    ' ',
                    StringSplitOptions.RemoveEmptyEntries
                )
            )
                found.Add((name, element));

            if (element.HasAttribute("itemscope"))
                continue;
            foreach (var child in element.Children.Reverse())
                pending.Push(child);
        }

        return found;
    }

    private static IEnumerable<IElement> SelectElements(
        IReadOnlyList<(string Name, IElement Element)> props,
        string name
    ) =>
        props
            .Where(prop => string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            .Select(prop => prop.Element);

    private static string? ReadText(
        IReadOnlyList<(string Name, IElement Element)> props,
        string name
    ) =>
        SelectElements(props, name)
            .Select(element => Clean(ReadValue(element)))
            .FirstOrDefault(text => text.Length > 0);

    private static string Clean(string? text) => TextCleaner.Clean(text);

    private static TimeSpan? ReadDuration(
        IReadOnlyList<(string Name, IElement Element)> props,
        string name
    ) => IsoDuration.Parse(ReadText(props, name));

    private static IReadOnlyList<string> ReadIngredients(
        IReadOnlyList<(string Name, IElement Element)> props
    )
    {
        var lines = SelectElements(props, "recipeIngredient")
            .Select(element => Clean(ReadValue(element)))
            .Where(line => line.Length > 0)
            .ToList();

        return lines.Count > 0
            ? lines
            :
            [
                .. SelectElements(props, "ingredients")
                    .Select(e => Clean(ReadValue(e)))
                    .Where(l => l.Length > 0),
            ];
    }

    private static void AddInstruction(IElement element, StepSectionsBuilder steps, int depth)
    {
        if (depth > 8)
            return;

        if (element.HasAttribute("itemscope"))
        {
            var props = ListProperties(element);
            if (IsType(element, "HowToSection"))
            {
                steps.BeginSection(ReadText(props, "name"));
                foreach (
                    var child in SelectElements(props, "itemListElement")
                        .Concat(SelectElements(props, "step"))
                )
                    AddInstruction(child, steps, depth + 1);
                steps.EndSection();
            }
            else
            {
                var step = ReadText(props, "text")
                    ?? ReadText(props, "name")
                    ?? Clean(element.TextContent);
                if (step.Length > 0)
                    steps.Add(step);
            }
        }
        else if (element.LocalName == "li")
        {
            var step = Clean(element.TextContent);
            if (step.Length > 0)
                steps.Add(step);
        }
        else
        {
            foreach (var line in TextCleaner.CleanLines(element.InnerHtml))
                steps.Add(line);
        }
    }

    private static string? ReadImage(IElement element, Uri pageUrl)
    {
        if (element.HasAttribute("itemscope"))
        {
            var props = ListProperties(element);
            return SelectElements(props, "url")
                .Concat(SelectElements(props, "contentUrl"))
                .Select(inner => ReadImage(inner, pageUrl))
                .FirstOrDefault(url => url is not null);
        }

        return PageUrls.ResolveAbsolute(ReadUrlAttribute(element), pageUrl);
    }

    private static string? ReadUrlAttribute(IElement element) =>
        element.LocalName switch
        {
            "img" or "source" or "audio" or "video" or "embed" or "iframe" or "track" =>
                element.GetAttribute("src"),
            "a" or "area" or "link" => element.GetAttribute("href"),
            "meta" => element.GetAttribute("content"),
            "object" => element.GetAttribute("data"),
            _ => null,
        };

    private static string? ReadAuthor(IElement element)
    {
        if (!element.HasAttribute("itemscope"))
            return
                Clean(
                    element.LocalName == "meta"
                        ? element.GetAttribute("content")
                        : element.TextContent
                )
                    is { Length: > 0 } name
                ? name
                : null;

        return ReadText(ListProperties(element), "name");
    }

    private static string? ReadValue(IElement element) =>
        element.LocalName switch
        {
            "meta" => element.GetAttribute("content"),
            "data" or "meter" => element.GetAttribute("value") ?? element.TextContent,
            "time" => element.GetAttribute("datetime") ?? element.TextContent,
            "img" or "source" or "audio" or "video" or "embed" or "iframe" or "track" =>
                element.GetAttribute("src"),
            "a" or "area" or "link" => element.GetAttribute("href"),
            "object" => element.GetAttribute("data"),
            _ => element.TextContent,
        };
}
