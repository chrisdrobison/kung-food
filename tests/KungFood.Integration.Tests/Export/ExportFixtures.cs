using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Integration.Tests.Export;

/// <summary>Recipes with fixed ids and times, comparable with checked-in files.</summary>
internal static class ExportFixtures
{
    public static readonly DateTimeOffset Created = new(2026, 11, 2, 10, 20, 30, TimeSpan.Zero);
    public static readonly DateTimeOffset Updated = new(2026, 11, 20, 18, 5, 0, TimeSpan.Zero);

    public static Guid CreateFixedId(int n) => new($"00000000-0000-7000-8000-{n:D12}");

    /// <summary>Creates an id generator whose ids no other test holds.</summary>
    public static Func<int, Guid> CreateOwnIdGenerator()
    {
        var own = new Dictionary<int, Guid>();
        return n => own.TryGetValue(n, out var id) ? id : own[n] = Guid.CreateVersion7();
    }

    public static Recipe CreateImportedApplePie(Func<int, Guid>? ids = null) =>
        CreateImportedApplePieWith(ids ?? CreateFixedId);

    private static Recipe CreateImportedApplePieWith(Func<int, Guid> Id) =>
        new(
            Id(1),
            "Grand-mère's Apple Pie",
            [
                new IngredientGroup(
                    Id(10),
                    "For the crust",
                    [
                        new IngredientLine(
                            Id(11),
                            "2 1/2 cups flour",
                            Quantity.Exact(new Rational(5, 2), Unit.Cup),
                            "flour",
                            null
                        ),
                        new IngredientLine(
                            Id(12),
                            "1/3 cup cold butter, cubed",
                            Quantity.Exact(new Rational(1, 3), Unit.Cup),
                            "butter",
                            "cold, cubed"
                        ),
                        new IngredientLine(Id(13), "pinch of salt", null, null, null),
                    ]
                ),
                new IngredientGroup(
                    Id(20),
                    "For the filling",
                    [
                        new IngredientLine(
                            Id(21),
                            "2-3 tbsp sugar",
                            Quantity.Range(2, 3, Unit.Tablespoon),
                            "sugar",
                            null
                        ),
                        new IngredientLine(
                            Id(22),
                            "6 apples, peeled",
                            Quantity.Exact(6),
                            "apples",
                            "peeled"
                        ),
                    ]
                ),
            ],
            [
                new StepGroup(
                    Id(30),
                    "Crust",
                    [
                        new Step(Id(31), "Rub the butter into the flour.", [new(Id(12), 8, 6)]),
                        new Step(Id(32), "Chill for 30 minutes."),
                    ]
                ),
                new StepGroup(
                    Id(40),
                    "Filling",
                    [
                        new Step(
                            Id(41),
                            "Toss the apples with the sugar.",
                            [new(Id(22), 9, 6), new(Id(21), 25, 5)]
                        ),
                        new Step(Id(42), "Bake until golden."),
                    ]
                ),
            ],
            Created,
            Updated,
            3,
            new RecipeProvenance(
                new Uri("https://recipes.example/apple-pie"),
                ExtractionSource.JsonLd,
                Id(50),
                new DateTimeOffset(2026, 11, 2, 10, 15, 0, TimeSpan.Zero),
                3
            )
        )
        {
            Yield = new RecipeYield(6, 8, "servings"),
            PrepMinutes = 15,
            CookMinutes = 90,
            TotalMinutes = 120,
            Notes = ["Keep the butter cold.", "Freezes well."],
            Tags = ["Dessert", "Fall"],
        };

    public static Recipe CreateHandwrittenToast(Func<int, Guid>? ids = null) =>
        CreateHandwrittenToastWith(ids ?? CreateFixedId);

    private static Recipe CreateHandwrittenToastWith(Func<int, Guid> Id) =>
        new(
            Id(2),
            "Toast",
            [
                new IngredientGroup(
                    Id(60),
                    null,
                    [new IngredientLine(Id(61), "1 slice bread", Quantity.Exact(1), "bread", null)]
                ),
            ],
            [new StepGroup(Id(70), null, [new Step(Id(71), "Toast the bread.")])],
            Created,
            Created,
            1
        );

    public static string ReadExpectedFile(string file) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Export", "Expected", file));
}
