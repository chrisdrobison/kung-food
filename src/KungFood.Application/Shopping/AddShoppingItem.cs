using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>
/// Puts a line typed by hand on the list, read by the ingredient line parser. <paramref name="ItemId"/> is an id made by the sender:
/// sending the same one again changes nothing.
/// </summary>
public sealed record AddShoppingItem(Caller Caller, string? Text, string? ItemId = null)
    : IHouseholdScoped;
