using KungFood.Domain.CookLog;

namespace KungFood.Repositories;

/// <summary>
/// Where cook log entries and their verdicts are kept. An entry of another household reads as absent.
/// Removing a recipe from the household removes its entries.
/// </summary>
public interface ICookLogRepository
{
    /// <summary>The recipe's entries with their verdicts, in no promised order. Empty when it has none, including when the household has no such recipe.</summary>
    Task<IReadOnlyList<CookLogEntry>> ListAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The entry with its verdicts, or null when the household has none with that id on that recipe.</summary>
    Task<CookLogEntry?> FindAsync(
        Guid householdId,
        Guid recipeId,
        Guid entryId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household's entries that answer one of the planned meals, with their verdicts. A meal with no entry gives none.</summary>
    Task<IReadOnlyList<CookLogEntry>> ListForPlannedMealsAsync(
        Guid householdId,
        IReadOnlyList<Guid> plannedMealIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>The newest date cooked of each of the household's recipes that has an entry.</summary>
    Task<IReadOnlyList<RecipeLastCooked>> ListLastCookedAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Each eater's two newest verdicts on each of the household's recipes, in one query. For one eater and recipe they come newest
    /// first; otherwise there is no promised order. An eater who gave one verdict has one, and one who gave none has none.
    /// </summary>
    Task<IReadOnlyList<RecipeEaterVerdict>> ListRecentVerdictsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Adds the entry with its verdicts. Nothing is kept when the household has no such recipe. An entry names its planned meal
    /// at most once in a household; a second one fails.
    /// </summary>
    Task AddAsync(
        Guid householdId,
        CookLogEntry entry,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Replaces the date, scale, note and verdicts of the household's entry with the same id and recipe; who recorded it and when stay.
    /// False, with nothing changed, when there is no such entry.
    /// </summary>
    Task<bool> ReplaceAsync(
        Guid householdId,
        CookLogEntry entry,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the entry with its verdicts. False when the household has no such entry on that recipe.</summary>
    Task<bool> RemoveAsync(
        Guid householdId,
        Guid recipeId,
        Guid entryId,
        CancellationToken cancellationToken = default
    );
}
