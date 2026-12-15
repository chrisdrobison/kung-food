using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

public sealed record RenamePantryLocation(Caller Caller, Guid LocationId, string? Name)
    : IHouseholdScoped;
