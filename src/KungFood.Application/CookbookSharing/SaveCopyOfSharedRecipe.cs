using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>Saves a copy of a recipe of a cookbook another household shares, to read or to edit, as a new recipe of the caller's household. Its photo is made from the largest WebP size of the original's, never from the uploaded file.</summary>
public sealed record SaveCopyOfSharedRecipe(Caller Caller, Guid CookbookId, Guid RecipeId)
    : IHouseholdScoped;
