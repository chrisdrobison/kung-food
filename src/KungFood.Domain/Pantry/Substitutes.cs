using System.Text.Json;
using KungFood.Domain.Foods;

namespace KungFood.Domain.Pantry;

/// <summary>
/// The substitutes people can use for a food, best first for each food. <see cref="Curated"/> is the table checked in
/// (<c>Data/substitutes.json</c>, embedded in this assembly).
/// </summary>
public sealed class Substitutes
{
    private const string Resource = "KungFood.Domain.Data.substitutes.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly Lazy<Substitutes> Loaded = new(Read);

    public Substitutes(IReadOnlyList<Substitute> all) => All = all;

    public static Substitutes Curated => Loaded.Value;

    public static Substitutes None { get; } = new([]);

    public IReadOnlyList<Substitute> All { get; }

    /// <summary>These substitutes without every one that uses one of the foods.</summary>
    public Substitutes Without(IReadOnlySet<string> foodIds) =>
        foodIds.Count == 0 ? this : new([.. All.Where(s => !s.With.Any(foodIds.Contains))]);

    /// <summary>
    /// The first substitute for the food that can be used now: every food of it is in the catalogue and on hand or a staple the pantry
    /// does not list, and at least one is on hand. Null when there is none.
    /// </summary>
    public Substitute? FindSubstitute(
        string foodId,
        FoodCatalogue catalogue,
        IReadOnlySet<string> onHand,
        IReadOnlySet<string> outOfStock
    ) =>
        All.FirstOrDefault(s =>
            s.Replaces == foodId
            && s.With.All(id =>
                catalogue.Find(id) is { } food
                && PantryRules.JudgeLineFit(food, onHand, outOfStock)
                    is LineFit.OnHand
                        or LineFit.Staple
            )
            && s.With.Any(onHand.Contains)
        );

    private static Substitutes Read()
    {
        using var stream = typeof(Substitutes).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"The resource {Resource} is missing.");
        var file = JsonSerializer.Deserialize<SubstitutesFile>(stream, Options)
            ?? throw new InvalidOperationException("The substitutes are empty.");
        return new([.. file.Substitutes.Select(s => new Substitute(s.Food, s.Use, s.How))]);
    }

    private sealed record SubstitutesFile(IReadOnlyList<SeedSubstitute> Substitutes);

    private sealed record SeedSubstitute(string Food, IReadOnlyList<string> Use, string How);
}
