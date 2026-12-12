using KungFood.Repositories;
using KungFood.Specs.Recipes;
using KungFood.Testing;

namespace KungFood.Specs.Cookbooks;

[InheritsTests]
public sealed class InMemoryCookbookContract : CookbookRepositoryContract
{
    private readonly InMemoryRecipeRepository _recipes = new();

    protected override Task<ICookbookRepository> CreateRepositoryAsync() =>
        Task.FromResult<ICookbookRepository>(new InMemoryCookbookRepository(_recipes));

    protected override Task<Guid> NewHouseholdAsync() => Task.FromResult(Guid.NewGuid());

    protected override Task AddRecipeAsync(Guid householdId, Guid recipeId) =>
        _recipes.AddAsync(householdId, ContractRecipes.Soup(recipeId), Guid.NewGuid());

    protected override Task RemoveRecipeAsync(Guid householdId, Guid recipeId) =>
        _recipes.RemoveAsync(householdId, recipeId);
}
