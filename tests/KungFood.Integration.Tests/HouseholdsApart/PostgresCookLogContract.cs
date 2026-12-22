using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.HouseholdsApart;

[InheritsTests]
public class PostgresCookLogContract : CookLogRepositoryContract
{
    private ContractHost? _host;

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private ContractHost Host => _host ??= new ContractHost(System);

    protected override Task<ICookLogRepository> CreateRepositoryAsync() =>
        Host.GetAsync<ICookLogRepository>();

    protected override Task<Guid> CreateHouseholdAsync() => Host.CreateHouseholdAsync();

    protected override async Task AddRecipeAsync(Guid householdId, Guid recipeId) =>
        await (await Host.GetAsync<IRecipeRepository>()).AddAsync(
            householdId,
            ContractRecipes.CreateSoup(recipeId),
            Host.GetAccountId(householdId)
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
