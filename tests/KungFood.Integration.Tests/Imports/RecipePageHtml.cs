using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace KungFood.Integration.Tests.Imports;

/// <summary>Builds a page holding a schema.org recipe; omitted parts are left out.</summary>
internal static class RecipePageHtml
{
    private static readonly JsonSerializerOptions Plain = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string BuildRecipePage(
        string? title,
        string[] ingredients,
        string[] steps,
        string[]? keywords = null,
        string[]? categories = null,
        string? image = null
    )
    {
        var recipe = new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Recipe",
        };
        if (title is not null)
            recipe["name"] = title;
        if (ingredients.Length > 0)
            recipe["recipeIngredient"] = ingredients;
        if (steps.Length > 0)
            recipe["recipeInstructions"] = steps.Select(step => new Dictionary<string, string>
            {
                ["@type"] = "HowToStep",
                ["text"] = step,
            });
        if (keywords is not null)
            recipe["keywords"] = keywords;
        if (categories is not null)
            recipe["recipeCategory"] = categories;
        if (image is not null)
            recipe["image"] = image;

        var json = JsonSerializer.Serialize(recipe, Plain);
        return $"""
            <html><head><script type="application/ld+json">{json}</script></head>
            <body><h1>{WebUtility.HtmlEncode(title ?? "")}</h1></body></html>
            """;
    }
}
