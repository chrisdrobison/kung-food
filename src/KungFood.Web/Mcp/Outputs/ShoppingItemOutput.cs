namespace KungFood.Web.Mcp.Outputs;

/// <param name="Amount">What to buy, ready to read; null when no line states an amount. A leading ~ marks a total estimated from average weights.</param>
/// <param name="Recipes">The recipes that asked for it; empty for an item added by hand.</param>
internal sealed record ShoppingItemOutput(
    Guid Id,
    string Name,
    bool Checked,
    string? Amount,
    bool AmountIsEstimate,
    IReadOnlyList<string> Recipes
);
