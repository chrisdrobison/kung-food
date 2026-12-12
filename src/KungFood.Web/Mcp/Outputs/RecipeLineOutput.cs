namespace KungFood.Web.Mcp.Outputs;

/// <param name="Amount">The amount at the recipe's scale and units, ready to read; empty for a line with no amount. A leading ~ marks a weight estimated from average weights.</param>
/// <param name="Item">The food and its note, or the line as written when it has no parts.</param>
/// <param name="Estimate">True when <paramref name="Amount"/> is an estimated weight.</param>
/// <param name="AsWritten">The line as the recipe's author wrote it, at scale 1.</param>
internal sealed record RecipeLineOutput(
    string Amount,
    string Item,
    bool Estimate,
    string AsWritten
);
