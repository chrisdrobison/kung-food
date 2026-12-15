using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>Puts the locations in the order given, which must name each of the household's locations once.</summary>
public sealed record ReorderPantryLocations(Caller Caller, IReadOnlyList<Guid> LocationIds)
    : IHouseholdScoped;
