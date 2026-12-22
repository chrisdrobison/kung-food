using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

public sealed record SetShoppingItemChecked(Caller Caller, Guid ItemId, bool Checked)
    : IHouseholdScoped;
