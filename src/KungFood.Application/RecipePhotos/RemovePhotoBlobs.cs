using KungFood.Domain.Blobs;
using KungFood.Domain.Households;

namespace KungFood.Application.RecipePhotos;

/// <summary>Removes blobs that a removed, replaced or deleted photo held, or that an import's copy of a page's photo held and no recipe took. Sent by the system in the transaction that dropped the photo's record, so the ids survive a crash; running it again is safe.</summary>
public sealed record RemovePhotoBlobs(Caller Caller, IReadOnlyList<BlobId> Blobs)
    : IHouseholdScoped;
