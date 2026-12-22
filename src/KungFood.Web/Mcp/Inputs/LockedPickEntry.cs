using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record LockedPickEntry(
    [property: Description(
        "The day to keep the pick on, yyyy-MM-dd; one of the days being proposed for, named once."
    )]
        string Day,
    [property: Description(
        "The recipe's id, as an earlier propose_week_plan gave it as the pick of that day. Each recipe once."
    )]
        string RecipeId
);
