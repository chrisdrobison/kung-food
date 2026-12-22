using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using KungFood.Domain.Imports;
using KungFood.Repositories;

namespace KungFood.DataSources.RecipePages;

/// <summary>
/// The visible text of a page: scripts, styles, templates, navigation, forms, side columns, comment sections and hidden elements
/// are dropped, block elements end a line, and the main or article element is preferred when it holds enough text.
/// A page-level header or footer is dropped, one inside the article is kept because the title is often there.
/// A page that shows almost nothing gives the title and description of its video when it carries YouTube's own data, else
/// its long description, as a social post's page does.
/// </summary>
internal sealed class AngleSharpReadableText : IReadableText
{
    private const int MaxHtmlLength = 16_000_000;
    private const int EnoughForAnArticle = 300;
    private const string VideoData = "var ytInitialPlayerResponse = ";

    private const string Dropped =
        "script, style, template, noscript, nav, aside, form, svg, iframe, object, embed, select, button, textarea, dialog, head, "
        + "[hidden], [aria-hidden='true'], #comments, #respond, .comments, .comment-list, .comments-area, .comment-respond, "
        + "section[id*='comment' i], div[id*='comment' i]";

    private static readonly HashSet<string> Blocks = new(StringComparer.OrdinalIgnoreCase)
    {
        "address",
        "article",
        "blockquote",
        "br",
        "dd",
        "details",
        "dl",
        "dt",
        "div",
        "fieldset",
        "figcaption",
        "figure",
        "footer",
        "h1",
        "h2",
        "h3",
        "h4",
        "h5",
        "h6",
        "header",
        "hr",
        "li",
        "main",
        "ol",
        "p",
        "pre",
        "section",
        "summary",
        "table",
        "tr",
        "ul",
    };

    public string Of(string html)
    {
        if (string.IsNullOrWhiteSpace(html) || html.Length > MaxHtmlLength)
            return "";

        try
        {
            var document = new HtmlParser().ParseDocument(html);
            var description = DescriptionOf(document);
            var video = ReadVideoText(document);
            foreach (var element in document.QuerySelectorAll(Dropped).Where(IsKept).ToList())
                element.Remove();
            foreach (var element in document.QuerySelectorAll("*").Where(IsHiddenByStyle).ToList())
                element.Remove();
            foreach (
                var element in document
                    .QuerySelectorAll("header, footer")
                    .Where(e => e.Closest("article, main") is null)
                    .ToList()
            )
                element.Remove();

            var body = document.Body;
            if (body is null)
                return "";

            var visible = TextOf(Preferred(body));
            return Capped(
                visible.Length >= EnoughForAnArticle ? visible
                : video is not null ? video
                : description.Length >= EnoughForAnArticle ? description
                : visible
            );
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return "";
        }
    }

    private static string DescriptionOf(IDocument document) =>
        document
            .QuerySelectorAll("meta[name='description' i], meta[property='og:description' i]")
            .Select(meta => Lines(meta.GetAttribute("content") ?? ""))
            .MaxBy(text => text.Length)
        ?? "";

    /// <summary>
    /// Reads the title and whole description of a YouTube page's video from the data in its script, since the page shows neither and
    /// cuts its description tag short. Returns null when the page has no such data or no description in it.
    /// </summary>
    private static string? ReadVideoText(IDocument document)
    {
        var script = document
            .QuerySelectorAll("script")
            .Select(element => element.TextContent)
            .FirstOrDefault(text => text.StartsWith(VideoData, StringComparison.Ordinal));
        if (script is null)
            return null;

        try
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(script[VideoData.Length..]));
            using var data = JsonDocument.ParseValue(ref reader);
            var details = data.RootElement.GetProperty("videoDetails");
            var description = details.GetProperty("shortDescription").GetString();
            return string.IsNullOrWhiteSpace(description)
                ? null
                : Lines($"{details.GetProperty("title").GetString()}\n{description}");
        }
        catch (Exception exception)
            when (exception is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    // Removing the document element's own ancestors is never wanted.
    private static bool IsKept(IElement element) =>
        !element.LocalName.Equals("html", StringComparison.OrdinalIgnoreCase)
        && !element.LocalName.Equals("body", StringComparison.OrdinalIgnoreCase);

    private static bool IsHiddenByStyle(IElement element)
    {
        if (element.GetAttribute("style") is not { Length: > 0 } style)
            return false;
        var compact = style.Replace(" ", "", StringComparison.Ordinal).ToLowerInvariant();
        return compact.Contains("display:none", StringComparison.Ordinal)
            || compact.Contains("visibility:hidden", StringComparison.Ordinal);
    }

    private static IElement Preferred(IElement body)
    {
        if (body.QuerySelector("main") is { } main && TextOf(main).Length >= EnoughForAnArticle)
            return main;

        var article = body.QuerySelectorAll("article")
            .Select(candidate => (Element: candidate, Length: TextOf(candidate).Length))
            .OrderByDescending(candidate => candidate.Length)
            .FirstOrDefault();
        return article.Element is not null && article.Length >= EnoughForAnArticle
            ? article.Element
            : body;
    }

    private static string TextOf(IElement root)
    {
        var text = new StringBuilder();
        var pending = new Stack<(INode Node, bool Leaving)>();
        pending.Push((root, false));
        while (pending.Count > 0)
        {
            var (node, leaving) = pending.Pop();
            switch (node)
            {
                case IText run when !leaving:
                    text.Append(run.Data).Append(' ');
                    break;
                case IElement element when leaving:
                    if (Blocks.Contains(element.LocalName))
                        text.Append('\n');
                    break;
                case IElement element:
                    if (Blocks.Contains(element.LocalName))
                        text.Append('\n');
                    pending.Push((element, true));
                    foreach (var child in element.ChildNodes.Reverse())
                        pending.Push((child, false));
                    break;
            }
        }

        return Lines(text.ToString());
    }

    private static string Lines(string text) =>
        string.Join(
            '\n',
            text.Split('\n').Select(ReadableText.Tidy).Where(line => line.Length > 0)
        );

    private static string Capped(string text) => ReadableText.Cut(text);
}
