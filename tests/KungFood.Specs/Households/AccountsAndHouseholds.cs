using KungFood.Repositories;
using KungFood.Specs.Accounts;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Households;

// The few in-memory ports the Models and Foods specs still need, and a clock the spec can move.
internal static class AccountsAndHouseholds
{
    public static Task<SpecSystem> StartAsync() => SpecSystem.StartAsync(Register);

    public static void Register(IServiceCollection services)
    {
        services.AddSingleton<FakeClock>();
        services.AddSingleton<TimeProvider>(sp => sp.GetRequiredService<FakeClock>());
        services.AddSingleton<InMemoryHouseholdRepository>();
        services.AddSingleton<IHouseholdRepository>(sp =>
            sp.GetRequiredService<InMemoryHouseholdRepository>()
        );
        services.AddSingleton<IFoodCatalogue, InMemoryFoodCatalogue>();
        services.AddSingleton<InMemoryAccountRepository>();
        services.AddSingleton<IAccountRepository>(sp =>
            sp.GetRequiredService<InMemoryAccountRepository>()
        );
    }
}
