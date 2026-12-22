using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>Recipes to stub as the bus's answers to the MCP tools.</summary>
internal static class McpRecipeFixtures
{
    public static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    public static Recipe CreatePancakes(
        Guid? id = null,
        int version = 1,
        RecipeProvenance? provenance = null,
        IReadOnlyList<string>? tags = null
    ) =>
        new(
            id ?? Guid.NewGuid(),
            "Pancakes",
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [
                        new IngredientLine(
                            Guid.NewGuid(),
                            "2 cups all-purpose flour",
                            Quantity.Exact(new Rational(2), Unit.Cup),
                            "all-purpose flour",
                            null
                        ),
                    ]
                ),
            ],
            [new StepGroup(Guid.NewGuid(), null, [new Step(Guid.NewGuid(), "Mix.")])],
            Day,
            Day,
            version,
            provenance
        )
        {
            Notes = ["Best warm."],
            Tags = tags ?? [],
        };

    public static ScaledRecipe CreateScaledRecipe(
        Recipe recipe,
        string amount = "2 cups",
        string? yield = null,
        Rational? scale = null,
        RecipeUnits units = RecipeUnits.Us,
        bool estimate = false
    ) =>
        new(
            recipe,
            scale ?? Rational.One,
            units,
            yield,
            [
                new ScaledIngredientGroup(
                    null,
                    [
                        new ScaledIngredientLine(
                            recipe.IngredientGroups[0].Lines[0].Id,
                            amount,
                            "all-purpose flour",
                            estimate,
                            $"{amount} all-purpose flour"
                        ),
                    ]
                ),
            ]
        );

    public static ImportDuplicate CreateSimilarDuplicate(Guid id) =>
        new(id, "Smoky lentil stew", DuplicateReason.SimilarContent);
}
