using System.ComponentModel;

namespace KungFood.Web.Mcp.Inputs;

internal sealed record CookVerdictEntry(
    [property: Description("The eater's id, as get_week_plan gives it in eaterRefs.")]
        string EaterId,
    [property: Description("Loved, Liked, Tolerated or Refused.")] string Verdict,
    [property: Description("A note on this verdict, at most 200 characters.")] string? Note = null
);
