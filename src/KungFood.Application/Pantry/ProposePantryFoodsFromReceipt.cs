using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>
/// Reads 1 to 3 photos of a shop receipt (JPEG, PNG or HEIC, each up to 20 MB) with a model and proposes the catalogue foods on it, for the member to confirm.
/// Nothing is kept: not the photos, not the answer.
/// </summary>
public sealed record ProposePantryFoodsFromReceipt(Caller Caller, IReadOnlyList<byte[]> Photos)
    : IHouseholdScoped;
