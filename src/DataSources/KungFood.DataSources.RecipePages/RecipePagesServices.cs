using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.RecipePages;

/// <summary>Registers the recipe page reader.</summary>
public static class RecipePagesServices
{
    public static void AddKungFoodRecipePages(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IRecipePageReader, AngleSharpRecipePageReader>();
        builder.Services.AddSingleton<IReadableText, AngleSharpReadableText>();
    }
}
