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

        var props = Properties(scope);
        var title = Text(props, "name");
        var ingredients = Ingredients(props);
        var steps = new StepSectionsBuilder();
        foreach (var element in Elements(props, "recipeInstructions"))
            AddInstruction(element, steps, 0);
        var sections = steps.Build();
        if (sections.Count == 0)
            sections = MicroformatInstructions(scope);
        if (title is null && ingredients.Count == 0 && sections.Count == 0)
            return null;

        return new ExtractedRecipe
        {
            Title = title,
            Ingredients = ingredients,
            StepSections = sections,
            Yield = Elements(props, "recipeYield")
                .Select(element => Clean(Value(element)))
                .Where(text => text.Length > 0)
                .OrderByDescending(text => text.Length)
                .FirstOrDefault(),
            Keywords = Words(props, "keywords"),
            Categories = Words(props, "recipeCategory"),
            Cuisines = Words(props, "recipeCuisine"),
            PrepTime = Duration(props, "prepTime"),
            CookTime = Duration(props, "cookTime"),
            TotalTime = Duration(props, "totalTime"),
            ImageUrl = Elements(props, "image")
                .Select(element => Image(element, pageUrl))
                .FirstOrDefault(url => url is not null),
            Author = Elements(props, "author")
                .Select(Author)
                .FirstOrDefault(name => name is not null),
            SourceUrl = canonical
                ?? PageUrls.Absolute(
                    Elements(props, "url").Select(Address).FirstOrDefault(url => url is not null),
                    pageUrl
                )
                ?? pageUrl.ToString(),
            Description = Text(props, "description"),
            Method = ExtractedMethod.Microdata,
        };
    }

    private static List<string> Words(
        IReadOnlyList<(string Name, IElement Element)> props,
        string name
    ) =>
        [
            .. Elements(props, name)
                .Select(element => Clean(Value(element)))
                .Where(text => text.Length > 0),
        ];

    // Jetpack's recipe block marks its directions with the h-recipe class only, not with an itemprop.
    private static IReadOnlyList<ExtractedStepSection> MicroformatInstructions(IElement scope) =>
        scope.QuerySelector(".e-instructions, .instructions") is { } directions
        && TextCleaner.Lines(directions.InnerHtml) is { Count: > 0 } steps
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

    private static IReadOnlyList<(string Name, IElement Element)> Properties(IElement scope)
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

    private static IEnumerable<IElement> Elements(
        IReadOnlyList<(string Name, IElement Element)> props,
        string name
    ) =>
        props
            .Where(prop => string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            .Select(prop => prop.Element);

    private static string? Text(
        IReadOnlyList<(string Name, IElement Element)> props,
        string name
    ) =>
        Elements(props, name)
            .Select(element => Clean(Value(element)))
            .FirstOrDefault(text => text.Length > 0);

    private static string Clean(string? text) => TextCleaner.Clean(text);

    private static TimeSpan? Duration(
        IReadOnlyList<(string Name, IElement Element)> props,
        string name
    ) => IsoDuration.Parse(Text(props, name));

    private static IReadOnlyList<string> Ingredients(
        IReadOnlyList<(string Name, IElement Element)> props
    )
    {
        var lines = Elements(props, "recipeIngredient")
            .Select(element => Clean(Value(element)))
            .Where(line => line.Length > 0)
            .ToList();

        return lines.Count > 0
            ? lines
            :
            [
                .. Elements(props, "ingredients")
                    .Select(e => Clean(Value(e)))
                    .Where(l => l.Length > 0),
            ];
    }

    private static void AddInstruction(IElement element, StepSectionsBuilder steps, int depth)
    {
        if (depth > 8)
            return;

        if (element.HasAttribute("itemscope"))
        {
            var props = Properties(element);
            if (IsType(element, "HowToSection"))
            {
                steps.BeginSection(Text(props, "name"));
                foreach (
                    var child in Elements(props, "itemListElement").Concat(Elements(props, "step"))
                )
                    AddInstruction(child, steps, depth + 1);
                steps.EndSection();
            }
            else
            {
                var step = Text(props, "text") ?? Text(props, "name") ?? Clean(element.TextContent);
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
            foreach (var line in TextCleaner.Lines(element.InnerHtml))
                steps.Add(line);
        }
    }

    private static string? Image(IElement element, Uri pageUrl)
    {
        if (element.HasAttribute("itemscope"))
        {
            var props = Properties(element);
            return Elements(props, "url")
                .Concat(Elements(props, "contentUrl"))
                .Select(inner => Image(inner, pageUrl))
                .FirstOrDefault(url => url is not null);
        }

        return PageUrls.Absolute(Address(element), pageUrl);
    }

    private static string? Address(IElement element) =>
        element.LocalName switch
        {
            "img" or "source" or "audio" or "video" or "embed" or "iframe" or "track" =>
                element.GetAttribute("src"),
            "a" or "area" or "link" => element.GetAttribute("href"),
            "meta" => element.GetAttribute("content"),
            "object" => element.GetAttribute("data"),
            _ => null,
        };

    private static string? Author(IElement element)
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

        return Text(Properties(element), "name");
    }

    private static string? Value(IElement element) =>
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
