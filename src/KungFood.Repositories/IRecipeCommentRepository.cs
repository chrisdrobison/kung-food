using KungFood.Domain.RecipeComments;

namespace KungFood.Repositories;

/// <summary>
/// Where the comments on recipes of shared cookbooks are kept. Every method takes the id of the household that has the cookbook,
/// whoever wrote the comment. A comment is kept when its recipe is taken out of the cookbook, and goes with the recipe or the cookbook when either is deleted.
/// </summary>
public interface IRecipeCommentRepository
{
    /// <summary>The comments on the recipe in the cookbook, oldest first, then by id.</summary>
    Task<IReadOnlyList<RecipeComment>> ListAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>How many comments each recipe has in the cookbook, by recipe id; a recipe with none is absent.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CountByRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The comments on the recipe in any of the household's cookbooks, oldest first, then by id.</summary>
    Task<IReadOnlyList<RecipeComment>> ListForRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The comment, or null when the recipe has none with that id in the cookbook.</summary>
    Task<RecipeComment?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        Guid commentId,
        CancellationToken cancellationToken = default
    );

    Task AddAsync(
        Guid householdId,
        RecipeComment comment,
        CancellationToken cancellationToken = default
    );

    /// <summary>False when the recipe has no comment with that id in the cookbook.</summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        Guid commentId,
        CancellationToken cancellationToken = default
    );
}
