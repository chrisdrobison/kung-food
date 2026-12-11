using FluentResults;

namespace KungFood.Application.Shopping;

/// <summary>The id given for an item to add by hand is not a non-empty GUID.</summary>
public sealed class ShoppingItemIdInvalid() : Error("the id of the item is not valid");
