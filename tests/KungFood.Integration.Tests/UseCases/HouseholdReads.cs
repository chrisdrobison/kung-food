using FluentResults;
using KungFood.Application.Models;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Models;
using KungFood.Domain.Recipes;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>What a household holds, read through the bus.</summary>
internal static class HouseholdReads
{
    /// <summary>Reads the household's model usage of this month.</summary>
    public static async Task<ModelUsageSummary> GetModelUsageAsync(
        this UseCaseSystem app,
        Caller who
    ) => await app.Send<ModelUsageSummary>(new GetModelUsage(who));

    /// <summary>Reads what is kept of the household's model key.</summary>
    public static async Task<SavedHouseholdModelKey?> GetModelKeyAsync(
        this UseCaseSystem app,
        Caller who
    ) => (await app.Send<Result<SavedHouseholdModelKey?>>(new GetHouseholdModelKey(who))).Value;

    /// <summary>Counts the household's recipes.</summary>
    public static async Task<int> CountRecipesAsync(this UseCaseSystem app, Caller who) =>
        (await app.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who))).Value.Count;
}
