namespace KungFood.Web.Mcp.Outputs;

/// <param name="Aisle">The aisle's name such as Produce; null for items the catalogue does not know.</param>
internal sealed record ShoppingAisleOutput(string? Aisle, IReadOnlyList<ShoppingItemOutput> Items);
