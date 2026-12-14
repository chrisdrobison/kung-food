using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Documents;

/// <summary>Registers the readers of uploaded PDF, Word and Paprika files.</summary>
public static class DocumentsServices
{
    public static void AddKungFoodDocuments(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IDocumentText, DocumentTextReader>();
        builder.Services.AddSingleton<IDocumentPictures, DocumentPicturesReader>();
        builder.Services.AddSingleton<IPaprikaRecipes, PaprikaRecipeReader>();
    }
}
