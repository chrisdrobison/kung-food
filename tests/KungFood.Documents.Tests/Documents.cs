using KungFood.DataSources.Documents;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.Documents.Tests;

/// <summary>The reader as the host registers it.</summary>
internal static class Documents
{
    private static readonly IDocumentTextReader Reader = Create();

    public static DocumentTextOutcome Read(byte[] content, ImportFileKind kind) =>
        Reader.Read(content, kind);

    private static readonly IDocumentPictureReader PictureReader = Services()
        .GetRequiredService<IDocumentPictureReader>();

    public static DocumentPicturesOutcome PicturesOf(byte[] content, ImportFileKind kind) =>
        PictureReader.ReadPictures(content, kind);

    private static readonly IPaprikaRecipeReader Paprika = Services()
        .GetRequiredService<IPaprikaRecipeReader>();

    public static PaprikaFileOutcome PaprikaRecipes(byte[] content, bool withPhotos = true) =>
        Paprika.Read(content, withPhotos);

    private static IDocumentTextReader Create() =>
        Services().GetRequiredService<IDocumentTextReader>();

    private static IServiceProvider Services()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.AddKungFoodDocuments();

        return builder.Build().Services;
    }
}
