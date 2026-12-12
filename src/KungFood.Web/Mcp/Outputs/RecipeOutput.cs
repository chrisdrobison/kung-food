namespace KungFood.Web.Mcp.Outputs;

/// <param name="Version">The recipe's version. To change the recipe with save_recipe, give this as <c>version</c>.</param>
/// <param name="Scale">The exact scale the amounts are worked out at, as a whole number or a fraction such as 3/2. 1 is the recipe as written.</param>
/// <param name="Units">US, Metric or Weight.</param>
/// <param name="Yield">What the recipe makes at this scale, such as "6 servings"; null when it has no yield.</param>
/// <param name="Source">Where the recipe came from, including an assistant that saved it; null for one written by hand.</param>
/// <param name="HasEstimatedWeights">True when some amount is a weight estimated from average weights (USDA), marked with ~.</param>
internal sealed record RecipeOutput(
    Guid Id,
    int Version,
    string Title,
    string Scale,
    string Units,
    string? Yield,
    int? PrepMinutes,
    int? CookMinutes,
    int? TotalMinutes,
    IReadOnlyList<RecipeIngredientGroupOutput> IngredientGroups,
    IReadOnlyList<RecipeStepGroupOutput> StepGroups,
    IReadOnlyList<string> Notes,
    IReadOnlyList<string> Tags,
    string? Source,
    bool HasEstimatedWeights
);
