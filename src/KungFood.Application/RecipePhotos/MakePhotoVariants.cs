using KungFood.Domain.Households;

namespace KungFood.Application.RecipePhotos;

/// <summary>Makes the variants and the placeholder of a photo that is processing, or records why it could not. Sent by the system after <see cref="AddRecipePhoto"/>; running it again after it finished or after the photo changed does nothing.</summary>
public sealed record MakePhotoVariants(Caller Caller, Guid RecipeId, Guid PhotoId)
    : IHouseholdScoped;
