using KungFood.Domain.Households;

namespace KungFood.Application.Storage;

/// <summary>Reads how many bytes the caller's household has stored: photos, imported files and uploaded archives.</summary>
public sealed record GetStorageUsed(Caller Caller) : IHouseholdScoped;
