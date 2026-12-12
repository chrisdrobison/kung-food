using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KungFood.Web.Tests;

// Sam the member and Robin, an eater with no login, in one household; any other household has nobody.
internal static class HouseholdOfTwo
{
    public static void Add(IServiceCollection services, Guid household, Guid sam, Guid robin)
    {
        var households = InMemoryHouseholdRepository.WhereEveryHouseholdExists();
        households.Add(
            new Household(household, "Test", [new Member(sam, "Sam", HouseholdRole.Owner)])
        );
        var eaters = new InMemoryEaterRepository();
        eaters.Add(household, new Eater(robin, "Robin", null, []));

        services.RemoveAll<IHouseholdRepository>();
        services.AddSingleton<IHouseholdRepository>(households);
        services.RemoveAll<IEaterRepository>();
        services.RemoveAll<InMemoryEaterRepository>();
        services.AddSingleton(eaters);
        services.AddSingleton<IEaterRepository>(eaters);
    }
}
