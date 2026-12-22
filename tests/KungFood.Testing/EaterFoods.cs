using KungFood.Domain.Eaters;

namespace KungFood.Testing;

/// <summary>Foods an eater must not or would rather not eat.</summary>
public static class EaterFoods
{
    /// <summary>Creates a food the eater is allergic to.</summary>
    public static EaterFoodExclusion CreateAllergy(string food) =>
        new(food, FoodExclusionKind.Allergy);

    /// <summary>Creates a food the eater avoids.</summary>
    public static EaterFoodExclusion CreateAvoidedFood(string food) =>
        new(food, FoodExclusionKind.Avoids);
}
