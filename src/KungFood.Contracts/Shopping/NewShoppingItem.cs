namespace KungFood.Contracts;

/// <summary>An item to add by hand.</summary>
/// <param name="Text">A line such as `oat milk` or `2 lemons`, at most 1000 characters. It is read by the ingredient line parser and matched to the catalogue by code.</param>
public sealed record NewShoppingItem(string? Text);
