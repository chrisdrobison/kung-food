using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;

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

    public static async Task<Import> ImportFileAsync(
        UseCaseSystem app,
        Caller caller,
        byte[] file,
        string fileName
    )
    {
        var started = await app.Send<Result<Import>>(new StartFileImport(caller, fileName, file));
        return await WaitUntilSettledAsync(app, caller, started.Value.Id);
    }

    /// <summary>Makes an upright JPEG; each test uses sizes no other does.</summary>
    public static async Task<byte[]> CreateJpegAsync(UseCaseSystem app, int width, int height)
    {
        var png = GeneratedPictures.CreatePng(width, height);
        return await app.UsePortAsync<IImageProcessor, byte[]>(async images =>
        {
            var made = await images.WriteVariantsAsync(
                png,
                [new ImageVariantRequest(ImageVariantFormat.Jpeg, Math.Max(width, height), 85)]
            );
            return made.Value![0].Content;
        });
    }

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
