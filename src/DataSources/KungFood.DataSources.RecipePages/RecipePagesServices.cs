using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.RecipePages;

public static class RecipePagesServices
{
    public static void AddKungFoodRecipePages(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IRecipePageReader, AngleSharpRecipePageReader>();
        builder.Services.AddSingleton<IReadableTextExtractor, AngleSharpReadableText>();
    }
}
