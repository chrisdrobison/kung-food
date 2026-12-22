using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

public sealed record GetImport(Caller Caller, Guid ImportId) : IHouseholdScoped;
