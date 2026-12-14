using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record NightEntry(
    [property: Description("The day this is for, yyyy-MM-dd; one of the days being proposed for.")]
        string Day,
    [property: Description(
        "Who eats that night, as eater ids from get_week_plan's eaterRefs. Leave out for everyone in the household."
    )]
        IReadOnlyList<string>? EaterIds = null,
    [property: Description(
        "The most minutes a recipe may take that night, 5 to 600. Leave out for no limit."
    )]
        int? BudgetMinutes = null
);
