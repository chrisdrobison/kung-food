using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>
/// Reads 1 to 3 photos of a shelf (JPEG, PNG or HEIC, each up to 10 MB) with a model and proposes the catalogue foods it names, for the member to confirm.
/// Nothing is kept: not the photos, not the answer.
/// </summary>
public sealed record ProposePantryFoodsFromPhotos(Caller Caller, IReadOnlyList<byte[]> Photos)
    : IHouseholdScoped;
