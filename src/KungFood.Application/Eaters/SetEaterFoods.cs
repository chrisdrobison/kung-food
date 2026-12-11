using KungFood.Domain.Eaters;
using KungFood.Domain.Households;

namespace KungFood.Application.Eaters;

/// <summary>Replaces the foods an eater in the caller's household does not eat. The list is checked whole and kept whole or not at all.</summary>
public sealed record SetEaterFoods(
    Caller Caller,
    Guid EaterId,
    IReadOnlyList<EaterFoodExclusion> Foods
) : IHouseholdScoped;
