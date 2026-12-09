using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Models;
using KungFood.Repositories;
using KungFood.Specs.Households;
using KungFood.Specs.Models;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace KungFood.Specs.Imports;

// The system with the in-memory imports, a scripted page fetcher and blob store, on top of accounts and households.
internal static class ImportsSystem
{
    public static readonly Uri Page = new("https://recipes.example/pancakes");

    public static Task<SpecSystem> StartAsync(
        decimal? monthlyCapUsd = null,
        Action<IServiceCollection>? replace = null
    ) =>
        SpecSystem.StartAsync(
            services =>
            {
                AccountsAndHouseholds.Register(services);
                services.AddSingleton<FakePageFetcher>();
                services.AddSingleton<IPageFetcher>(sp => sp.GetRequiredService<FakePageFetcher>());
                services.AddSingleton<FakeRecipePageReader>();
                services.AddSingleton<IRecipePageReader>(sp =>
                    sp.GetRequiredService<FakeRecipePageReader>()
                );
                services.AddSingleton<FakeDocumentText>();
                services.AddSingleton<IDocumentText>(sp =>
                    sp.GetRequiredService<FakeDocumentText>()
                );
                services.AddSingleton<FakeDocumentPictures>();
                services.AddSingleton<IDocumentPictures>(sp =>
                    sp.GetRequiredService<FakeDocumentPictures>()
                );
                services.AddSingleton<FakeImageProcessor>();
                services.AddSingleton<IImageProcessor>(sp =>
                    sp.GetRequiredService<FakeImageProcessor>()
                );
                services.AddSingleton<FakeReadableText>();
                services.AddSingleton<IReadableText>(sp =>
                    sp.GetRequiredService<FakeReadableText>()
                );
                services.AddSingleton<FakeModelGateway>(_ =>
                {
                    var gateway = new FakeModelGateway();
                    gateway.IsUnavailable("no model is configured");
                    return gateway;
                });
                services.AddSingleton<IModelGateway>(sp =>
                    sp.GetRequiredService<FakeModelGateway>()
                );
                services.AddSingleton<InMemoryModelUsageRepository>();
                services.AddSingleton<IModelUsageRepository>(sp =>
                    sp.GetRequiredService<InMemoryModelUsageRepository>()
                );
                services.AddSingleton(
                    monthlyCapUsd is { } cap ? new ModelBudget(cap) : new ModelBudget()
                );
                services.AddSingleton<InMemoryBlobStore>();
                services.AddSingleton<IBlobStore>(sp => sp.GetRequiredService<InMemoryBlobStore>());
                replace?.Invoke(services);
            },
            DurabilityMode.Solo
        );

    public static FetchedPage PageOf(string html, Uri? finalUrl = null) =>
        new(System.Text.Encoding.UTF8.GetBytes(html), finalUrl ?? Page, "text/html");

    public static ExtractedRecipe Pancakes() =>
        new()
        {
            Title = "Buttermilk Pancakes",
            Ingredients = ["1 1/2 cups flour, sifted", "2 eggs"],
            StepSections = [new(null, ["Whisk.", "Fry."])],
            ImageUrl = "https://recipes.example/p.jpg",
            Method = ExtractedMethod.JsonLd,
        };

    public static async Task<Import> StartedAsync(SpecSystem system, Caller caller, Uri url) =>
        (await system.Send<Result<Import>>(new StartImport(caller, url.AbsoluteUri))).Value;

    public static async Task<Import> SettledAsync(SpecSystem system, Caller caller, Guid importId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (true)
        {
            var read = await system.Send<Result<Import>>(new GetImport(caller, importId));
            if (
                read.Value.Status is not (ImportStatus.Queued or ImportStatus.Fetched)
                || DateTime.UtcNow > deadline
            )
                return read.Value;
            await Task.Delay(20);
        }
    }
}
