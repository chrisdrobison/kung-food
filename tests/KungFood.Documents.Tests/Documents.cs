using KungFood.DataSources.Documents;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.Documents.Tests;

/// <summary>The reader as the host registers it.</summary>
internal static class Documents
{
    private static readonly IDocumentText Reader = Create();

    public static DocumentTextOutcome Read(byte[] content, ImportFileKind kind) =>
        Reader.Read(content, kind);

    private static IDocumentText Create()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.AddKungFoodDocuments();

        return builder.Build().Services.GetRequiredService<IDocumentText>();
    }
}
