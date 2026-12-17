using KungFood.Domain.Cookbooks;

namespace KungFood.Repositories;

/// <summary>
/// Where cookbooks and their recipes in order are kept. A cookbook of another household reads as absent.
/// Removing a recipe from the household removes it from every cookbook.
/// </summary>
public interface ICookbookRepository
{
    /// <summary>The household's cookbooks by name, then id, each with how many recipes it holds.</summary>
    Task<IReadOnlyList<CookbookListing>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The cookbook with its recipe ids in order, or null when the household has none with that id.</summary>
    Task<Cookbook?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The id of the household's cookbook whose name has this key (<see cref="Cookbook.NameKey"/>), or null.</summary>
    Task<Guid?> FindIdByNameKeyAsync(
        Guid householdId,
        string nameKey,
        CancellationToken cancellationToken = default
    );

    /// <summary>Adds the cookbook with its recipes in order. False, with nothing kept, when another cookbook of the household has the same name key.</summary>
    Task<bool> AddAsync(
        Guid householdId,
        Cookbook cookbook,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Replaces the name, description and updated time of the household's cookbook with the same id; its recipes are left alone.
    /// False, with nothing changed, when another cookbook of the household has the same name key or there is no such cookbook.
    /// </summary>
    Task<bool> UpdateDetailsAsync(
        Guid householdId,
        Cookbook cookbook,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the cookbook and its place for each recipe; the recipes stay. False when the household has no such cookbook.</summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Puts the recipe at the end of the cookbook. Nothing changes when it is already there or the household has no such cookbook or recipe.
    /// With <paramref name="addedBy"/>, the place keeps who added the recipe and when (<paramref name="at"/>); without it, neither is kept.
    /// </summary>
    Task AddRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        Guid? addedBy = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>Takes the recipe out of the cookbook and closes the gap. Nothing changes when it is not there.</summary>
    Task RemoveRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Puts the cookbook's recipes in the order given, which holds each of them once.</summary>
    Task SetOrderAsync(
        Guid householdId,
        Guid cookbookId,
        IReadOnlyList<Guid> recipeIds,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household's cookbooks that hold the recipe, by name, then id.</summary>
    Task<IReadOnlyList<CookbookRef>> ListForRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );
}
