using KungFood.Domain.Eaters;
using KungFood.Domain.Households;

namespace KungFood.Application.Eaters;

/// <summary>Replaces an eater's name and dietary flags. A member's name is their display name and cannot be changed here.</summary>
public sealed record UpdateEater(
    Caller Caller,
    Guid EaterId,
    string Name,
    IReadOnlyList<DietaryFlag> DietaryFlags
) : IHouseholdScoped;
