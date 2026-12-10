using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>Takes an item off the list with all its contributions.</summary>
public sealed record DeleteShoppingItem(Caller Caller, Guid ItemId) : IHouseholdScoped;
