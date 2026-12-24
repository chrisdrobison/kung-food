using KungFood.Domain.Foods;

namespace KungFood.Domain.Shopping;

/// <summary>The things to buy of one aisle. <paramref name="Aisle"/> is null for those the catalogue does not know.</summary>
public sealed record ThingsToBuyAisle(FoodAisle? Aisle, IReadOnlyList<ThingToBuy> Things);
