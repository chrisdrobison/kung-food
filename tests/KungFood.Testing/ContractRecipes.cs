using KungFood.Domain.Recipes;

namespace KungFood.Testing;

/// <summary>A small valid recipe for the contracts of ports that refer to recipes.</summary>
public static class ContractRecipes
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    public static Recipe CreateSoup(Guid id, string title = "Soup")
    {
        var line = new IngredientLine(Guid.NewGuid(), "water", null, "water", null);
        return new Recipe(
            id,
            title,
            [new IngredientGroup(Guid.NewGuid(), null, [line])],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [new Step(Guid.NewGuid(), "Boil the water.", [])]
                ),
            ],
            Saved,
            Saved,
            1
        );
    }
}
