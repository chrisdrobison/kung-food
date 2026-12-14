namespace KungFood.Web.Mcp.Outputs;

/// <param name="Id">The new cook log entry's id.</param>
/// <param name="CookedOn">The date cooked, <c>yyyy-MM-dd</c>.</param>
/// <param name="Scale">The exact scale, a whole number or a fraction such as 3/2.</param>
internal sealed record CookLoggedOutput(
    Guid Id,
    Guid RecipeId,
    string CookedOn,
    string Scale,
    string? Note,
    IReadOnlyList<CookLoggedVerdictOutput> Verdicts
);
