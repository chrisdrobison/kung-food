using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KungFood.Domain.Foods;

/// <summary>
/// The foods checked in to the repository (<c>Foods/foods.json</c>, embedded in this assembly): the one source the migrator loads into
/// Postgres and the in-memory fakes are built from.
/// </summary>
public static class FoodSeed
{
    private const string Resource = "KungFood.Domain.Foods.foods.json";

    private static readonly Lazy<IReadOnlyList<Food>> Loaded = new(Read);

    public static IReadOnlyList<Food> Foods => Loaded.Value;

    /// <summary>The catalogue built from <see cref="Foods"/>.</summary>
    public static FoodCatalogue Catalogue() => new(Foods);

    /// <summary>
    /// A fingerprint of the foods and of the matcher's rules: what changes whenever a recipe's match may change.
    /// </summary>
    public static string Hash(IEnumerable<Food> foods)
    {
        var text = new StringBuilder().Append("matcher:").Append(FoodCatalogue.MatcherVersion);
        text.Append(";descriptors:").Append(FoodDescriptors.Count);
        foreach (var food in foods.OrderBy(f => f.Id, StringComparer.Ordinal))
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
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static IReadOnlyList<Food> Read()
    {
        using var stream = typeof(FoodSeed).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"The resource {Resource} is missing.");
        var file = JsonSerializer.Deserialize<SeedFile>(
            stream,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
        ) ?? throw new InvalidOperationException("The food seed is empty.");
        return
        [
            .. file.Foods.Select(f => new Food(
                f.Id,
                f.Name,
                f.OtherNames ?? [],
                Enum.Parse<FoodCategory>(f.Category),
                Enum.Parse<FoodAisle>(f.Aisle)
            )),
        ];
    }

    private sealed record SeedFile(List<SeedFood> Foods);

    private sealed record SeedFood(
        string Id,
        string Name,
        List<string>? OtherNames,
        string Category,
        string Aisle
    );
}
