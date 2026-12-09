using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.Documents;

/// <summary>Registers the reader of uploaded PDF and Word files.</summary>
public static class DocumentsServices
{
    public static void AddKungFoodDocuments(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IDocumentText, DocumentTextReader>();
        builder.Services.AddSingleton<IDocumentPictures, DocumentPicturesReader>();
    }
}
