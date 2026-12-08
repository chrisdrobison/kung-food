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
}
