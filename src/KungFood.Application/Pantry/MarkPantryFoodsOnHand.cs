using KungFood.Domain.Households;
using KungFood.Domain.Pantry;

namespace KungFood.Application.Pantry;

/// <summary>
/// Puts 1 to 100 catalogue foods or own items in locations as have, all or nothing: added when absent, low or out turned to have, an exact amount left as it is.
/// </summary>
public sealed record MarkPantryFoodsOnHand(Caller Caller, IReadOnlyList<PantryPlacement> Entries)
    : IHouseholdScoped;
