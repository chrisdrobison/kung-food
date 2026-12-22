using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

/// <summary>The real Postgres adapters in one scope, and households seeded for a port contract to use.</summary>
public sealed class ContractHost(RunningSystem system) : IAsyncDisposable
{
    private readonly Dictionary<Guid, Guid> _accounts = [];
    private ServiceProvider? _services;
    private AsyncServiceScope _scope;

    public async Task<T> GetAsync<T>()
        where T : notnull
    {
        if (_services is null)
        {
            _services = await ApplicationHost.Build(system);
            _scope = _services.CreateAsyncScope();
        }
        return _scope.ServiceProvider.GetRequiredService<T>();
    }

    public async Task<Guid> CreateHouseholdAsync()
    {
        var seeded = await Databases.SeedTwoHouseholds(system);
        _accounts[seeded.HouseholdA] = seeded.AccountA;
        return seeded.HouseholdA;
    }

    public Guid GetAccountId(Guid householdId) => _accounts[householdId];

    public async ValueTask DisposeAsync()
    {
        if (_services is null)
            return;
        await _scope.DisposeAsync();
        await _services.DisposeAsync();
    }
}
