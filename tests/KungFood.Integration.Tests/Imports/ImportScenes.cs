using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Imports;

/// <summary>Import steps and a readable recipe page the tests share.</summary>
internal static class ImportScenes
{
    public static string CreatePancakesHtml() => """
        <html><head><title>Buttermilk Pancakes</title>
        <script type="application/ld+json">
        {"@context":"https://schema.org","@type":"Recipe","name":"Buttermilk Pancakes",
         "recipeIngredient":["1 1/2 cups flour, sifted","2 eggs"],
         "recipeInstructions":[{"@type":"HowToStep","text":"Whisk."},{"@type":"HowToStep","text":"Fry."}]}
        </script></head><body><h1>Buttermilk Pancakes</h1></body></html>
        """;

    /// <summary>Letters no other test uses, to put in a title or a line so the model calls a test makes are its own.</summary>
    public static string CreateUniqueWord() =>
        new([.. Enumerable.Range(0, 8).Select(_ => (char)('a' + Random.Shared.Next(26)))]);

    public static async Task<Import> StartImportAsync(UseCaseSystem app, Caller caller, Uri url) =>
        (await app.Send<Result<Import>>(new StartImport(caller, url.AbsoluteUri))).Value;

    public static async Task<Import> WaitUntilSettledAsync(
        UseCaseSystem app,
        Caller caller,
        Guid importId
    )
    {
        Import? read = null;
        await Eventually.MustHoldAsync(
            async () =>
            {
                read = (await app.Send<Result<Import>>(new GetImport(caller, importId))).Value;
                return read.Status is not (ImportStatus.Queued or ImportStatus.Fetched);
            },
            $"import {importId} to leave Queued and Fetched"
        );
        return read!;
    }

    public static async Task<Import> ReadAsync(UseCaseSystem app, Caller caller, Guid importId) =>
        (await app.Send<Result<Import>>(new GetImport(caller, importId))).Value;
}
