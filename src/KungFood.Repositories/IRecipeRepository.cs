using KungFood.Domain.Recipes;

namespace KungFood.Repositories;

/// <summary>Where recipes are kept. A recipe of another household reads as absent.</summary>
public interface IRecipeRepository
{
    /// <summary>The household's recipes by title, then id.</summary>
    Task<IReadOnlyList<RecipeListing>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The recipe with its groups, lines and steps in order, or null when the household has none with that id.</summary>
    Task<Recipe?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Adds a new recipe to the household. An ingredient quantity is exact or an exact range.</summary>
    Task AddAsync(Guid householdId, Recipe recipe, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the recipe's title, groups, lines and steps with those of <paramref name="recipe"/>, which carries the next version.
    /// Rows whose ids it names are kept, in their new place and order; the others are removed. Nothing changes and false
    /// comes back when the household has no such recipe or its stored version is not <paramref name="expectedVersion"/>.
    /// </summary>
    Task<bool> ReplaceAsync(
        Guid householdId,
        Recipe recipe,
        int expectedVersion,
        CancellationToken cancellationToken = default
    );
}
