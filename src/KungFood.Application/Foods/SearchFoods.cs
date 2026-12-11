using KungFood.Domain.Households;

namespace KungFood.Application.Foods;

/// <summary>Finds catalogue foods by any of their names, at most 20. The catalogue is shared, but only a member of a household may ask.</summary>
public sealed record SearchFoods(Caller Caller, string Text) : IHouseholdScoped;
