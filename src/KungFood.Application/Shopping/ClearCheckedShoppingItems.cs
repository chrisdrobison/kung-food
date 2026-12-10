using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>Takes every checked item off the list.</summary>
public sealed record ClearCheckedShoppingItems(Caller Caller) : IHouseholdScoped;
