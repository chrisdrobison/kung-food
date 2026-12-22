using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

public sealed record ClearCheckedShoppingItems(Caller Caller) : IHouseholdScoped;
