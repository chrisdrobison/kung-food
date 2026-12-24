using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Reads one of the pictures a drafted import of the caller's household was read from, as an upright JPEG. The original is never given.</summary>
/// <param name="Caller">The member and household asking.</param>
/// <param name="ImportId">The import's id.</param>
/// <param name="Index">The picture's place, from 0.</param>
public sealed record GetImportSourcePicture(Caller Caller, Guid ImportId, int Index)
    : IHouseholdScoped;
