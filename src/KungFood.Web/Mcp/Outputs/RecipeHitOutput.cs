namespace KungFood.Web.Mcp.Outputs;

/// <param name="MatchedIn">Where the search matched when it was not the title: ingredient, step, note or tag.</param>
/// <param name="MatchedText">The matching part's text.</param>
/// <param name="LastCookedOn">The newest date the recipe was cooked on, <c>yyyy-MM-dd</c>.</param>
internal sealed record RecipeHitOutput(
    Guid Id,
    string Title,
    IReadOnlyList<string> Tags,
    string? MatchedIn,
    string? MatchedText,
    string? LastCookedOn
);
