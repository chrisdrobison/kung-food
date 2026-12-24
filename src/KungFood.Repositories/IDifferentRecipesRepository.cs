using KungFood.Domain.Cookbooks;

namespace KungFood.Repositories;

/// <summary>
/// The pairs of recipes a household has said are different. A pair goes when either recipe is deleted. Another household's pairs read as
/// absent.
/// </summary>
public interface IDifferentRecipesRepository
{
    /// <summary>The household's pairs whose two recipes are both among <paramref name="recipeIds"/>.</summary>
    Task<IReadOnlySet<RecipePair>> ListAmongAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Keeps every pair among the recipes. A pair already kept stays; a recipe the household does not have is left out.
    /// </summary>
    Task RememberAllAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes every pair among the recipes.</summary>
    Task ForgetAllAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    );
}
