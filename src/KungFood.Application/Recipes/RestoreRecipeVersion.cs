using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Makes the recipe match one of its saved versions, keeping that version's ids, and saves the result as a new version.
/// </summary>
/// <param name="Version">The saved version to restore.</param>
/// <param name="ExpectedVersion">The version the caller last saw; a different stored version refuses the restore.</param>
public sealed record RestoreRecipeVersion(
    Caller Caller,
    Guid RecipeId,
    int Version,
    int? ExpectedVersion
) : IHouseholdScoped;
