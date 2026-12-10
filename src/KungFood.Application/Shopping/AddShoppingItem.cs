using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>Puts a line typed by hand on the list, read by the ingredient line parser.</summary>
public sealed record AddShoppingItem(Caller Caller, string? Text) : IHouseholdScoped;
