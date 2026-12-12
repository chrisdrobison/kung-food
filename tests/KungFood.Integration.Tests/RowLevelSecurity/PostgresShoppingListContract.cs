using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.RowLevelSecurity;

[InheritsTests]
public sealed class PostgresShoppingListContract : ShoppingListRepositoryContract
{
    private ContractHost? _host;

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private ContractHost Host => _host ??= new ContractHost(System);

    protected override Task<IShoppingListRepository> CreateRepositoryAsync() =>
        Host.GetAsync<IShoppingListRepository>();

    protected override Task<Guid> NewHouseholdAsync() => Host.NewHouseholdAsync();

    [After(Test)]
    public async Task DisposeHost()
    {
        if (_host is not null)
            await _host.DisposeAsync();
    }
}
