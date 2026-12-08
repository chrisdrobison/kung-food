using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Reads one import of the caller's household.</summary>
public sealed record GetImport(Caller Caller, Guid ImportId) : IHouseholdScoped;
