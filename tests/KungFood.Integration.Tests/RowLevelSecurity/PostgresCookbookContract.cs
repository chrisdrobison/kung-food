using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.RowLevelSecurity;

[InheritsTests]
public sealed class PostgresCookbookContract : CookbookRepositoryContract
{
    private ContractHost? _host;

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private ContractHost Host => _host ??= new ContractHost(System);

    protected override Task<ICookbookRepository> CreateRepositoryAsync() =>
        Host.GetAsync<ICookbookRepository>();

    protected override Task<Guid> NewHouseholdAsync() => Host.NewHouseholdAsync();

    protected override async Task AddRecipeAsync(Guid householdId, Guid recipeId) =>
        await (await Host.GetAsync<IRecipeRepository>()).AddAsync(
            householdId,
            ContractRecipes.Soup(recipeId),
            Host.AccountOf(householdId)
        );

    protected override async Task RemoveRecipeAsync(Guid householdId, Guid recipeId) =>
        await (await Host.GetAsync<IRecipeRepository>()).RemoveAsync(householdId, recipeId);

    [After(Test)]
    public async Task DisposeHost()
    {
        if (_host is not null)
            await _host.DisposeAsync();
    }
}
