using KungFood.Domain.Cookbooks;

namespace KungFood.Repositories;

/// <summary>
/// Where cookbooks and their recipes in order are kept. A cookbook of another household reads as absent.
/// Removing a recipe from the household removes it from every cookbook.
/// </summary>
public interface ICookbookRepository
{
    /// <summary>Every cookbook of the household, as <see cref="FindAsync"/> reads one, by name, then id.</summary>
    Task<IReadOnlyList<Cookbook>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The cookbook with its recipes in no section and its sections, each in order, or null when the household has none with that id.</summary>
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

    /// <summary>Adds the cookbook with its recipes and sections in order. False, with nothing kept, when another cookbook of the household has the same name key.</summary>
    Task<bool> AddAsync(
        Guid householdId,
        Cookbook cookbook,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Replaces the name, description, colour and updated time of the household's cookbook with the same id; its recipes are left alone.
    /// False, with nothing changed, when another cookbook of the household has the same name key or there is no such cookbook.
    /// </summary>
    Task<bool> UpdateDetailsAsync(
        Guid householdId,
        Cookbook cookbook,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Keeps the recipe a member chose for the cookbook's picture, or none, whether or not it is in the cookbook. False when the
    /// household has no such cookbook.
    /// </summary>
    Task<bool> SetCoverAsync(
        Guid householdId,
        Guid cookbookId,
        Guid? recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the cookbook and its place for each recipe; the recipes stay. False when the household has no such cookbook.</summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Puts the recipe at the end of the recipes in no section. Nothing changes when it is already there or the household has no such cookbook or recipe.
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

    /// <summary>Takes the recipe out of the cookbook, and so out of its section, and closes the gap. Nothing changes when it is not there.</summary>
    Task RemoveRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Puts the cookbook's recipes and sections in the order given: the recipes in no section, then each section with its recipes.
    /// A recipe or section the order leaves out stays in its section (or in none) and goes last there; an id the cookbook does not hold is ignored.
    /// </summary>
    Task SetOrderAsync(
        Guid householdId,
        Guid cookbookId,
        IReadOnlyList<Guid> unsectionedRecipeIds,
        IReadOnlyList<CookbookSectionOrder> sections,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Makes an empty section at the end of the cookbook. <see cref="CookbookSectionChangeResult.NameTaken"/> and <see cref="CookbookSectionChangeResult.Full"/> leave everything as it was.</summary>
    Task<CookbookSectionChangeResult> AddSectionAsync(
        Guid householdId,
        Guid cookbookId,
        CookbookSection section,
        int limit,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Puts recipes in no section into existing and new sections, all or none. <see cref="CookbookSectionChangeResult.Mismatch"/> when a recipe
    /// or section is gone, or a recipe is in a section now.
    /// </summary>
    Task<CookbookSectionChangeResult> AddSuggestedSectionsAsync(
        Guid householdId,
        Guid cookbookId,
        IReadOnlyList<CookbookSectionOrder> into,
        IReadOnlyList<CookbookSection> made,
        int limit,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Gives the section a new name, leaving its recipes and place alone.</summary>
    Task<CookbookSectionChangeResult> RenameSectionAsync(
        Guid householdId,
        Guid cookbookId,
        Guid sectionId,
        string name,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the section and puts its recipes, in their order, at the end of the recipes in no section. False when there is no such section.</summary>
    Task<bool> RemoveSectionAsync(
        Guid householdId,
        Guid cookbookId,
        Guid sectionId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );

    /// <summary>Every recipe each of the household's cookbooks holds, in one query and in no promised order.</summary>
    Task<IReadOnlyList<CookbookMembership>> ListMembershipsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household's cookbooks that hold the recipe, by name, then id.</summary>
    Task<IReadOnlyList<CookbookRef>> ListForRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );
}
