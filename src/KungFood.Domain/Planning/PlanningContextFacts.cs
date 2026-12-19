using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;

namespace KungFood.Domain.Planning;

/// <summary>What <see cref="PlanningContextRules.From"/> chooses from. <paramref name="Verdicts"/> are each eater's two newest on a recipe, newest first.</summary>
public sealed record PlanningContextFacts(
    WeekPlan Plan,
    DateOnly Today,
    IReadOnlyList<Eater> Eaters,
    IReadOnlyList<RecipeListing> Recipes,
    IReadOnlyList<RecipeLastCooked> LastCooked,
    IReadOnlyList<RecipeEaterVerdict> Verdicts,
    HouseholdPantry Pantry,
    FoodCatalogue Foods,
    IReadOnlyList<RecipeTagCount> Tags
);
