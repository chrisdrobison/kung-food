using KungFood.Repositories;
using KungFood.Specs.Eaters;
using KungFood.Specs.Accounts;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Households;

// The system with the in-memory accounts and households that registration writes together.
internal static class AccountsAndHouseholds
{
    public static Task<SpecSystem> StartAsync() =>
        SpecSystem.StartAsync(services =>
        {
            services.AddSingleton<InMemoryHouseholdRepository>();
            services.AddSingleton<IHouseholdRepository>(sp => sp.GetRequiredService<InMemoryHouseholdRepository>());
            services.AddSingleton<InMemoryEaterRepository>();
            services.AddSingleton<IEaterRepository>(sp => sp.GetRequiredService<InMemoryEaterRepository>());
            services.AddSingleton<InMemoryAccountRepository>();
            services.AddSingleton<IAccountRepository>(sp => sp.GetRequiredService<InMemoryAccountRepository>());
        });
}
