using KungFood.Contracts;
using KungFood.SampleData.Model;

namespace KungFood.SampleData.Filling;

/// <summary>Makes the missing pantry locations and stocks the empty ones.</summary>
public static class PantryFiller
{
    public static async Task FillPantryAsync(Account account, Tally tally)
    {
        foreach (var wanted in account.Data.Pantry ?? [])
        {
            var item = $"Pantry, {wanted.Location}";
            var pantry = await account.Api.GetAsync<PantryDetail>(
                account.BuildPath("pantry"),
                item
            );
            var location = FindLocation(pantry, wanted.Location);
            if (location is null)
            {
                pantry = await account.Api.PostAsync<PantryDetail>(
                    account.BuildPath("pantry/locations"),
                    new NewPantryLocation(wanted.Location),
                    item
                );
                location = FindLocation(pantry, wanted.Location)!;
            }

            if (location.Stock.Count > 0)
            {
                foreach (var _ in wanted.Foods)
                    tally.CountKept();
                continue;
            }

            foreach (var food in wanted.Foods)
            {
                await account.Api.PostAsync(
                    account.BuildPath($"pantry/locations/{location.Id}/stock"),
                    await BuildStockAsync(account, food),
                    $"{item}: {food.Name ?? food.Food}"
                );
                tally.CountAdded();
            }
        }
    }

    private static PantryLocationDetail? FindLocation(PantryDetail pantry, string name) =>
        pantry.Locations.FirstOrDefault(l =>
            l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
        );

    private static async Task<NewPantryStock> BuildStockAsync(Account account, PantryFoodData food)
    {
        var quantity = QuantityParser.ParseQuantity(
            food.Quantity,
            $"Pantry, {food.Name ?? food.Food}"
        );
        var amount = quantity is null ? null : new PantryAmount(quantity, food.Unit);
        var foodId = food.Food is { } wanted ? await FindFoodIdAsync(account, wanted) : null;
        return new NewPantryStock(
            food.State,
            foodId,
            amount,
            foodId is null ? food.Name ?? food.Food : null
        );
    }

    private static async Task<string?> FindFoodIdAsync(Account account, string name)
    {
        var found = await account.Api.GetAsync<List<FoundFoodDetail>>(
            account.BuildPath($"foods?q={Uri.EscapeDataString(name)}"),
            $"Food {name}"
        );
        return (found.FirstOrDefault(f => f.Exact) ?? found.FirstOrDefault())?.Id;
    }
}
