namespace KungFood.Contracts;

/// <summary>An item to add by hand.</summary>
/// <param name="Text">A line such as `oat milk` or `2 lemons`, at most 1000 characters. It is read by the ingredient line parser and matched to the catalogue by code.</param>
/// <param name="Id">An id made by the sender, a GUID. When the household's list already has an item or a line with this id, nothing changes and the list is returned as it is, so sending the same item twice adds it once. When left out, the server makes the id.</param>
public sealed record NewShoppingItem(string? Text, string? Id = null);
