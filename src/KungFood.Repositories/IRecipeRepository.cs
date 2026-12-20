using KungFood.Domain.Recipes;

namespace KungFood.Repositories;

/// <summary>Where recipes are kept. A recipe of another household reads as absent.</summary>
public interface IRecipeRepository
{
    /// <summary>
    /// The household's recipes by title, then id. With <paramref name="tagKeys"/> (<see cref="TagKey"/>s) only those that have all of them.
    /// With <paramref name="cookbookId"/> only the recipes in that cookbook.
    /// </summary>
    Task<IReadOnlyList<RecipeListing>> ListAsync(
        Guid householdId,
        IReadOnlyList<string>? tagKeys = null,
        Guid? cookbookId = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// The household's recipes that match <paramref name="text"/> in their title, ingredient lines, notes or steps, best first,
    /// at most <paramref name="limit"/> of them. Each carries where it matched unless the title did. A search nothing matches is empty.
    /// Only recipes that have all of <paramref name="tagKeys"/> are searched. Tags are searched too.
    /// With <paramref name="cookbookId"/> only recipes in that cookbook are searched.
    /// </summary>
    Task<IReadOnlyList<RecipeListing>> SearchAsync(
        Guid householdId,
        string text,
        int limit,
        IReadOnlyList<string>? tagKeys = null,
        Guid? cookbookId = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// The tags in use on the household's recipes with how many recipes have each, most used first, then by label. A tag is one key;
    /// its label is the one on the most recently created recipe that has it.
    /// </summary>
    Task<IReadOnlyList<RecipeTagCount>> ListTagsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>What each of the household's recipes is compared by for duplicates, without loading the recipes. Newest first, at most <paramref name="limit"/> of them.</summary>
    Task<IReadOnlyList<RecipeFingerprint>> ListFingerprintsAsync(
        Guid householdId,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>The same as <see cref="ListFingerprintsAsync"/> for only the household's recipes among <paramref name="recipeIds"/>, with no limit, in no set order.</summary>
    Task<IReadOnlyList<RecipeFingerprint>> ListFingerprintsOfAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// The text and food of every ingredient line of every recipe of the household, in one read, in recipe order within each recipe.
    /// What the catalogue matcher needs and nothing else.
    /// </summary>
    Task<IReadOnlyList<RecipeLineText>> ListIngredientLinesAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The same lines as <see cref="ListIngredientLinesAsync(Guid, CancellationToken)"/>, in one read, of only the household's recipes among <paramref name="recipeIds"/>.</summary>
    Task<IReadOnlyList<RecipeLineText>> ListIngredientLinesOfAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whether the household has a recipe with this id.</summary>
    Task<bool> ExistsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The titles and yields of the household's recipes among <paramref name="recipeIds"/>, by id. A recipe the household lacks is not in it.</summary>
    Task<IReadOnlyDictionary<Guid, LinkedRecipe>> ListLinkedAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>Every link from a recipe of the household to a recipe it uses, in no set order.</summary>
    Task<IReadOnlyList<SubRecipeLink>> ListSubRecipeLinksAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The recipe with its groups, lines and steps in order, and the title of each recipe a line uses, or null when the household has none with that id.</summary>
    Task<Recipe?> FindAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// The household's recipes among <paramref name="recipeIds"/> as <see cref="FindAsync"/> reads one, in a fixed number of reads, in no set order.
    /// A recipe the household lacks is not in it.
    /// </summary>
    Task<IReadOnlyList<Recipe>> ListByIdsAsync(
        Guid householdId,
        IReadOnlyCollection<Guid> recipeIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Adds a new recipe to the household, saved by <paramref name="savedBy"/>, and keeps it as version 1 of its history in the
    /// same transaction. An ingredient quantity is exact or an exact range.
    /// </summary>
    Task AddAsync(
        Guid householdId,
        Recipe recipe,
        Guid savedBy,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Replaces the recipe's title, groups, lines and steps with those of <paramref name="recipe"/>, which carries the next version.
    /// Rows whose ids it names are kept, in their new place and order; the others are removed. Nothing changes and false
    /// comes back when the household has no such recipe or its stored version is not <paramref name="expectedVersion"/>.
    /// The new state is kept as a version of the recipe's history, saved by <paramref name="savedBy"/> (an account's id converts to it), in the same transaction.
    /// </summary>
    Task<bool> ReplaceAsync(
        Guid householdId,
        Recipe recipe,
        int expectedVersion,
        RecipeSavedBy savedBy,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Removes the recipe with its groups, lines, steps, links and saved versions in one transaction. False, with nothing changed,
    /// when the household has no such recipe. Deleting a recipe removes it.
    /// </summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The recipe's stored saves, newest first. Empty when it has none, including when the household has no such recipe.</summary>
    Task<IReadOnlyList<RecipeSave>> ListVersionsAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The recipe as it was at a saved version, or null when the household has no such recipe or the recipe no such version.</summary>
    Task<Recipe?> FindVersionAsync(
        Guid householdId,
        Guid recipeId,
        int version,
        CancellationToken cancellationToken = default
    );
}
