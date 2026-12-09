using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Reads the preview of the photo kept with one import of the caller's household. The original is never read.</summary>
public sealed record GetImportImage(Caller Caller, Guid ImportId) : IHouseholdScoped;
