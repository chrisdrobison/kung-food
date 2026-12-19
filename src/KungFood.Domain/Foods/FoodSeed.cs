using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KungFood.Kitchen;

namespace KungFood.Domain.Foods;

/// <summary>
/// The foods checked in to the repository (<c>Foods/foods.json</c> and the USDA weights in <c>Foods/food-weights.json</c>, both embedded in
/// this assembly): the one source the migrator loads into Postgres and the catalogue is built from.
/// </summary>
public static class FoodSeed
{
    private const string FoodsResource = "KungFood.Domain.Foods.foods.json";
    private const string WeightsResource = "KungFood.Domain.Foods.food-weights.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly Lazy<IReadOnlyList<Food>> Loaded = new(Read);

    public static IReadOnlyList<Food> Foods => Loaded.Value;

    /// <summary>The catalogue built from <see cref="Foods"/>.</summary>
    public static FoodCatalogue Catalogue() => new(Foods);

    /// <summary>
    /// A fingerprint of the foods, their weights and the matcher's rules: what changes whenever a recipe's match or a food's weights may change.
    /// </summary>
    public static string Hash(IEnumerable<Food> foods)
    {
        var text = new StringBuilder().Append("matcher:").Append(FoodCatalogue.MatcherVersion);
        text.Append(";descriptors:").Append(FoodDescriptors.Count);
        foreach (var food in foods.OrderBy(f => f.Id, StringComparer.Ordinal))
        {
            text.Append('\n')
                .Append(food.Id)
                .Append('|')
                .Append(food.Name)
                .Append('|')
                .Append(food.Category)
                .Append('|')
                .Append(food.Aisle)
                .Append('|')
                .AppendJoin('|', food.OtherNames);
            if (food.FdcId is { } fdcId)
                text.Append("\nfdc:").Append(fdcId);
            if (food.Unsized is { } unsized)
                text.Append("\nunsized:").Append(unsized);
            if (food.ScaleMode != ScaleMode.Linear)
                text.Append("\nscale:").Append(food.ScaleMode);
            foreach (var p in food.Portions)
                text.Append("\nportion:")
                    .Append(p.Measure)
                    .Append('/')
                    .Append(p.Preparation)
                    .Append('/')
                    .Append(p.Amount)
                    .Append('/')
                    .Append(p.Grams)
                    .Append('/')
                    .Append(p.Source);
        }
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static IReadOnlyList<Food> Read()
    {
        var file = Deserialize<SeedFile>(FoodsResource)
            ?? throw new InvalidOperationException("The food seed is empty.");
        var weights = (
            Deserialize<WeightsFile>(WeightsResource)
            ?? throw new InvalidOperationException("The food weights are empty.")
        ).Foods.ToDictionary(w => w.Id);

        var unknown = weights.Keys.Except(file.Foods.Select(f => f.Id)).FirstOrDefault();
        if (unknown is not null)
            throw new InvalidOperationException(
                $"The weights name '{unknown}', which is not a food."
            );

        return
        [
            .. file.Foods.Select(f =>
            {
                var food = new Food(
                    f.Id,
                    f.Name,
                    f.OtherNames ?? [],
                    Enum.Parse<FoodCategory>(f.Category),
                    Enum.Parse<FoodAisle>(f.Aisle)
                );
                food = weights.TryGetValue(f.Id, out var w)
                    ? food with
                    {
                        FdcId = w.FdcId,
                        Portions = [.. w.Portions.Select(p => ToPortion(f.Id, p))],
                    }
                    : food;
                food = f.ScaleMode is null
                    ? food
                    : food with
                    {
                        ScaleMode = Enum.Parse<ScaleMode>(f.ScaleMode),
                    };
                return f.Unsized is null
                    ? food
                    : food with
                    {
                        Unsized = CheckedUnsized(food, f.Unsized),
                    };
            }),
        ];
    }

    private static string CheckedUnsized(Food food, string measure)
    {
        if (!PortionMeasures.IsCount(measure))
            throw new InvalidOperationException(
                $"'{food.Id}' has the unsized default '{measure}', which is not a count measure."
            );
        if (food.Portions.Count > 0 && food.Portions.All(p => p.Measure != measure))
            throw new InvalidOperationException(
                $"'{food.Id}' has the unsized default '{measure}', which is not one of its portions."
            );
        return measure;
    }

    private static FoodPortion ToPortion(string foodId, SeedPortion portion)
    {
        if (!PortionMeasures.All.Contains(portion.Measure))
            throw new InvalidOperationException(
                $"'{foodId}' has the unknown measure '{portion.Measure}'."
            );
        if (
            portion.Preparation is not null
            && !PortionPreparations.All.Contains(portion.Preparation)
        )
            throw new InvalidOperationException(
                $"'{foodId}' has the unknown preparation '{portion.Preparation}'."
            );
        var amount = ExactDecimal.Parse(portion.Amount);
        var grams = ExactDecimal.Parse(portion.Grams);
        if (amount.Sign <= 0 || grams.Sign <= 0)
            throw new InvalidOperationException($"'{foodId}' has a portion that is not positive.");
        return new FoodPortion(
            portion.Measure,
            portion.Preparation,
            amount,
            grams,
            PortionSource.Usda
        );
    }

    private static T? Deserialize<T>(string resource)
    {
        using var stream = typeof(FoodSeed).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The resource {resource} is missing.");
        return JsonSerializer.Deserialize<T>(stream, Options);
    }

    private sealed record SeedFile(List<SeedFood> Foods);

    private sealed record SeedFood(
        string Id,
        string Name,
        List<string>? OtherNames,
        string Category,
        string Aisle,
        string? Unsized,
        string? ScaleMode
    );

    private sealed record WeightsFile(List<SeedWeights> Foods);

    private sealed record SeedWeights(string Id, int FdcId, List<SeedPortion> Portions);

    private sealed record SeedPortion(
        string Measure,
        string? Preparation,
        string Amount,
        string Grams
    );
}
