namespace KungFood.Contracts;

/// <summary>Whether an item is checked off.</summary>
/// <param name="Checked">True to check it, false to uncheck it.</param>
public sealed record ShoppingItemChecked(bool Checked);
