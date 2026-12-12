using KungFood.Repositories;
using KungFood.Specs.Recipes;
using KungFood.Testing;

namespace KungFood.Specs.CookLog;

[InheritsTests]
public sealed class InMemoryCookLogContract : CookLogRepositoryContract
{
    private readonly InMemoryRecipeRepository _recipes = new();

    protected override Task<ICookLogRepository> CreateRepositoryAsync() =>
        Task.FromResult<ICookLogRepository>(new InMemoryCookLogRepository(_recipes));

    protected override Task<Guid> NewHouseholdAsync() => Task.FromResult(Guid.NewGuid());

    protected override Task AddRecipeAsync(Guid householdId, Guid recipeId) =>
        _recipes.AddAsync(householdId, ContractRecipes.Soup(recipeId), Guid.NewGuid());

    protected override Task RemoveRecipeAsync(Guid householdId, Guid recipeId) =>
        _recipes.RemoveAsync(householdId, recipeId);
}
