using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

[InheritsTests]
public sealed class PostgresModelUsageContract : ModelUsageRepositoryContract
{
    private readonly List<ServiceProvider> _hosts = [];

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    protected override async Task<IModelUsageRepository> CreateRepositoryAsync()
    {
        var services = await ApplicationHost.Build(System);
        _hosts.Add(services);
        return services.CreateScope().ServiceProvider.GetRequiredService<IModelUsageRepository>();
    }

    protected override async Task<Guid> NewHouseholdAsync() =>
        (await Databases.SeedTwoHouseholds(System)).HouseholdA;

    [After(Test)]
    public async Task DisposeHosts()
    {
        foreach (var host in _hosts)
            await host.DisposeAsync();
    }
}
