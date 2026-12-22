using System.Text.Json;

namespace KungFood.Domain.Pantry;

/// <summary>
/// Groups of catalogue foods that do much the same job in a dish, closest first. <see cref="Curated"/> is the list checked in
/// (<c>Data/similar-foods.json</c>, embedded in this assembly).
/// </summary>
public sealed class SimilarFoods
{
    private const string Resource = "KungFood.Domain.Data.similar-foods.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly Lazy<SimilarFoods> Loaded = new(Read);

    public SimilarFoods(IReadOnlyList<IReadOnlyList<string>> groups) => Groups = groups;

    public static SimilarFoods Curated => Loaded.Value;

    public static SimilarFoods None { get; } = new([]);

    public IReadOnlyList<IReadOnlyList<string>> Groups { get; }

    /// <summary>These groups without the foods.</summary>
    public SimilarFoods Without(IReadOnlySet<string> foodIds) =>
        foodIds.Count == 0
            ? this
            : new([
                .. Groups.Select(g =>
                    (IReadOnlyList<string>)[.. g.Where(id => !foodIds.Contains(id))]
                ),
            ]);

    /// <summary>The foods like this one, once each: the groups in order, then the foods of each group in order.</summary>
    public IReadOnlyList<string> FindSimilar(string foodId) =>
        [
            .. Groups
                .Where(g => g.Contains(foodId))
                .SelectMany(g => g)
                .Where(id => id != foodId)
                .Distinct(),
        ];

    private static SimilarFoods Read()
    {
        using var stream = typeof(SimilarFoods).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"The resource {Resource} is missing.");
        var file = JsonSerializer.Deserialize<SimilarFoodsFile>(stream, Options)
            ?? throw new InvalidOperationException("The similar foods are empty.");
        return new(file.Groups);
    }

    private sealed record SimilarFoodsFile(IReadOnlyList<IReadOnlyList<string>> Groups);
}
