namespace KungFood.Web.Mcp.Outputs;

/// <param name="Changed">False when nothing was changed: the call was held for confirmation, or every entry was refused.</param>
/// <param name="NeedsConfirmation">True when the call had a remove entry without confirm: nothing was changed, and calling again with confirm true applies it all.</param>
/// <param name="Results">What happened to each entry, in order; empty when the call needs confirmation.</param>
/// <param name="WouldRemove">The items a call that needs confirmation would remove.</param>
/// <param name="List">The shopping list as it stands now.</param>
internal sealed record ShoppingListUpdateOutput(
    bool Changed,
    bool NeedsConfirmation,
    IReadOnlyList<ShoppingChangeResultOutput> Results,
    IReadOnlyList<ShoppingItemRefOutput> WouldRemove,
    ShoppingListOutput List
);
