using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Planning;

/// <summary>Eaters, foods and pantries for the planning and pantry rules.</summary>
internal static class EaterAndPantryExamples
{
    /// <summary>Creates an eater who is not a member, with the foods they do not eat.</summary>
    public static Eater CreateEater(string name, params EaterFoodExclusion[] foods) =>
        new(Guid.NewGuid(), name, null, []) { FoodExclusions = foods };

    /// <summary>Creates a catalogue food matched to a line.</summary>
    public static LineFood CreateLineFood(string name, FoodCategory category) =>
        new(Guid.NewGuid(), new Food(name, name, [], category, FoodAisle.Produce));

    /// <summary>Creates a pantry with one location that holds the given foods.</summary>
    public static HouseholdPantry CreatePantry(params (string Food, StockState State)[] stock) =>
        new([
            new PantryLocation(
                Guid.NewGuid(),
                "Cupboard",
                [.. stock.Select(s => new PantryStock(Guid.NewGuid(), s.Food, s.State, null))]
            ),
        ]);
}
