using KungFood.Domain.Households;

namespace KungFood.Application.Shopping;

/// <summary>Checks or unchecks an item.</summary>
public sealed record SetShoppingItemChecked(Caller Caller, Guid ItemId, bool Checked)
    : IHouseholdScoped;
