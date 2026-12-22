using KungFood.DataSources.Documents;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.Documents.Tests;

/// <summary>The reader as the host registers it.</summary>
internal static class DocumentReaderHost
{
    private static readonly IDocumentTextReader Reader = Create();

    public static DocumentTextOutcome ReadText(byte[] content, ImportFileKind kind) =>
        Reader.Read(content, kind);

    private static readonly IDocumentPictureReader PictureReader = BuildServices()
        .GetRequiredService<IDocumentPictureReader>();

    public static DocumentPicturesOutcome ReadPictures(byte[] content, ImportFileKind kind) =>
        PictureReader.ReadPictures(content, kind);

    private static readonly IPaprikaRecipeReader Paprika = BuildServices()
        .GetRequiredService<IPaprikaRecipeReader>();

    public static PaprikaFileOutcome ReadPaprikaRecipes(byte[] content, bool withPhotos = true) =>
        Paprika.Read(content, withPhotos);

    private static IDocumentTextReader Create() =>
        BuildServices().GetRequiredService<IDocumentTextReader>();

    private static IServiceProvider BuildServices()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.AddKungFoodDocuments();

        return builder.Build().Services;
    }
}
