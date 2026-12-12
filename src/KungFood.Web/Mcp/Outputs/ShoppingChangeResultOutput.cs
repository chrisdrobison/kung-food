namespace KungFood.Web.Mcp.Outputs;

/// <param name="Position">The entry's place in the call, from 1.</param>
/// <param name="Action">The entry's action: add, check, uncheck or remove.</param>
/// <param name="Result">added, joined (an add that went onto an item already on the list), checked, unchecked, removed or refused.</param>
/// <param name="Item">The item the entry added, joined, checked, unchecked or removed; absent when it was refused.</param>
internal sealed record ShoppingChangeResultOutput(
    int Position,
    string Action,
    string Result,
    string Message,
    ShoppingItemRefOutput? Item
);
