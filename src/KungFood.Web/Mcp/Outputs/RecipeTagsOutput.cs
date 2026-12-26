namespace KungFood.Web.Mcp.Outputs;

/// <param name="Id">The recipe's id.</param>
/// <param name="Version">The recipe's version now.</param>
/// <param name="Tags">The recipe's tags now, in order.</param>
/// <param name="Before">The tags it had before this call, in order.</param>
internal sealed record RecipeTagsOutput(
    Guid Id,
    string Title,
    int Version,
    IReadOnlyList<string> Tags,
    IReadOnlyList<string> Before
);
