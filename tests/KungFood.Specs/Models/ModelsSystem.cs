using FluentResults;
using KungFood.Application.Models;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Interactors.Models;
using KungFood.Repositories;
using KungFood.Specs.Households;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Models;

// The system with a scripted model gateway and in-memory usage, on top of accounts and households.
internal static class ModelsSystem
{
    public sealed record Proposal(string Title);

    public static readonly ModelPrice OneAndFivePerMillion = new(1m, 5m);

    public static Task<SpecSystem> StartAsync(decimal? monthlyCapUsd = null) =>
        SpecSystem.StartAsync(services =>
        {
            AccountsAndHouseholds.Register(services);
            services.AddSingleton<FakeModelGateway>();
            services.AddSingleton<IModelGateway>(sp => sp.GetRequiredService<FakeModelGateway>());
            services.AddSingleton<InMemoryModelUsageRepository>();
            services.AddSingleton<IModelUsageRepository>(sp =>
                sp.GetRequiredService<InMemoryModelUsageRepository>()
            );
            services.AddSingleton(
                monthlyCapUsd is { } cap ? new ModelBudget(cap) : new ModelBudget()
            );
        });

    public static ModelUsage Used(long inputTokens, long outputTokens, ModelPrice? price = null) =>
        new("a-model", inputTokens, outputTokens, price ?? OneAndFivePerMillion);

    public static Task<Result> Ask(SpecSystem system, Caller caller) =>
        Ask(system, caller, "extract");

    public static async Task<Result> Ask(SpecSystem system, Caller caller, string input)
    {
        var asked = await system
            .Fake<ModelCaller>()
            .AskAsync<Proposal>(caller, ModelCapability.ExtractRecipe, "Read the recipe.", input);
        return asked.ToResult();
    }

    public static async Task<ModelUsageSummary> UsageOf(SpecSystem system, Caller caller) =>
        await system.Send<ModelUsageSummary>(new GetModelUsage(caller));
}
