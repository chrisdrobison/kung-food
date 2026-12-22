using KungFood.Domain.Households;

namespace KungFood.Application.Eaters;

public sealed record GetEater(Caller Caller, Guid EaterId) : IHouseholdScoped;
