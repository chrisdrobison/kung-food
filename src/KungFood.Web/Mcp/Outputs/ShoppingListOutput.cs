namespace KungFood.Web.Mcp.Outputs;

internal sealed record ShoppingListOutput(
    int ItemCount,
    int CheckedCount,
    IReadOnlyList<ShoppingAisleOutput> Aisles
);
