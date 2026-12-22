using KungFood.DataSources.RecipePages;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.RecipePages.Tests;

/// <summary>The reader as the host registers it, and the pages saved under <c>src/fixtures/recipe-pages</c>.</summary>
internal static class RecipePageReading
{
    public static readonly Uri Url = new("https://example.com/recipes/smoky-lentil-stew");

    private static readonly IRecipePageReader Reader = CreateReader();

    public static ExtractedRecipe? Read(string page) => Reader.Read(ReadPageHtml(page), Url);

    public static ExtractedRecipe? ReadHtml(string html) => Reader.Read(html, Url);

    public static ExtractedRecipe? ReadJsonLd(string json) =>
        ReadHtml(
            $"<html><head><script type=\"application/ld+json\">{json}</script></head><body></body></html>"
        );

    public static string ReadPageHtml(string page) =>
        File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "fixtures", "recipe-pages", $"{page}.html")
        );

    private static IRecipePageReader CreateReader()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.AddKungFoodRecipePages();

        return builder.Build().Services.GetRequiredService<IRecipePageReader>();
    }
}
