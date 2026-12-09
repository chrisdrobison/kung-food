using KungFood.Domain.Households;

namespace KungFood.Application.RecipePhotos;

/// <summary>Removes the photo of the caller's recipe with its original and every variant.</summary>
public sealed record RemoveRecipePhoto(Caller Caller, Guid RecipeId) : IHouseholdScoped;
