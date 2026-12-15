using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record WeekMealEntry(
    [property: Description(
        "The day to cook it, yyyy-MM-dd; it must be a day of the week the call names."
    )]
        string Day,
    [property: Description("The recipe's id, as search_recipes or propose_week_plan gives it.")]
        string RecipeId,
    [property: Description(
        "How much to cook, as an exact fraction or decimal such as 1/2, 3/2 or 0.5. Leave out for 1."
    )]
        string? Scale = null,
    [property: Description(
        "Who eats it, as eater ids from get_week_plan or the eaters of a day of propose_week_plan. Leave out for everyone in the household, as the app does."
    )]
        IReadOnlyList<string>? EaterIds = null,
    [property: Description("A note on the meal, at most 200 characters.")] string? Note = null,
    [property: Description(
        "True for leftovers of an earlier meal, not a second meal: recipeId is then the recipe of the meal they are of, which the week holds on that day or an earlier one or another entry of the call adds. Leave out for a recipe meal."
    )]
        bool Leftovers = false
);
