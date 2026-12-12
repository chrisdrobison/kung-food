using KungFood.Domain.Cookbooks;
using KungFood.Repositories;

namespace KungFood.Testing;

/// <summary>
/// No household has a cookbook, and none can be made: enough for a handler of another slice that only reads them.
/// It goes when the last slice that needs it is tested on Postgres; a test about cookbooks belongs there already.
/// </summary>
public sealed class NoCookbooks : ICookbookRepository
{
    public Task<IReadOnlyList<CookbookListing>> ListAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<CookbookListing>>([]);

    public Task<Cookbook?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<Cookbook?>(null);

    public Task<Guid?> FindIdByNameKeyAsync(
        Guid householdId,
        string nameKey,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<Guid?>(null);

    public Task<IReadOnlyList<CookbookRef>> ListForRecipeAsync(
        Guid householdId,
        Guid recipeId,
        CancellationToken cancellationToken = default
    ) => Task.FromResult<IReadOnlyList<CookbookRef>>([]);

    public Task<bool> AddAsync(
        Guid householdId,
        Cookbook cookbook,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> UpdateDetailsAsync(
        Guid householdId,
        Cookbook cookbook,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task<bool> RemoveAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task AddRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task RemoveRecipeAsync(
        Guid householdId,
        Guid cookbookId,
        Guid recipeId,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public Task SetOrderAsync(
        Guid householdId,
        Guid cookbookId,
        IReadOnlyList<Guid> recipeIds,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();
}
