using KungFood.Repositories;
using KungFood.Specs.Accounts;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using KungFood.Specs.Invitations;
using KungFood.Specs.Recipes;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Households;

// The system with the in-memory accounts and households that registration writes together, and a clock the spec can move.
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
        services.AddSingleton<InMemoryEaterRepository>();
        services.AddSingleton<IEaterRepository>(sp =>
            sp.GetRequiredService<InMemoryEaterRepository>()
        );
        services.AddSingleton<InMemoryRecipeRepository>();
        services.AddSingleton<IRecipeRepository>(sp =>
            sp.GetRequiredService<InMemoryRecipeRepository>()
        );
        services.AddSingleton<IFoodCatalogue, InMemoryFoodCatalogue>();
        services.AddSingleton<InMemoryRecipePhotoRepository>();
        services.AddSingleton<IRecipePhotoRepository>(sp =>
            sp.GetRequiredService<InMemoryRecipePhotoRepository>()
        );
        services.AddSingleton<InMemoryCookbookRepository>(sp =>
            new(sp.GetRequiredService<IRecipeRepository>())
        );
        services.AddSingleton<ICookbookRepository>(sp =>
            sp.GetRequiredService<InMemoryCookbookRepository>()
        );
        services.AddSingleton<InMemoryCookLogRepository>(sp =>
            new(sp.GetRequiredService<IRecipeRepository>())
        );
        services.AddSingleton<ICookLogRepository>(sp =>
            sp.GetRequiredService<InMemoryCookLogRepository>()
        );
        services.AddSingleton<InMemoryShoppingListRepository>();
        services.AddSingleton<IShoppingListRepository>(sp =>
            sp.GetRequiredService<InMemoryShoppingListRepository>()
        );
        services.AddSingleton<InMemoryWeekPlanRepository>();
        services.AddSingleton<IWeekPlanRepository>(sp =>
            sp.GetRequiredService<InMemoryWeekPlanRepository>()
        );
        services.AddSingleton<InMemoryCalendarFeedRepository>();
        services.AddSingleton<ICalendarFeedRepository>(sp =>
            sp.GetRequiredService<InMemoryCalendarFeedRepository>()
        );
        services.AddSingleton<InMemoryAccessTokenRepository>();
        services.AddSingleton<IAccessTokenRepository>(sp =>
            sp.GetRequiredService<InMemoryAccessTokenRepository>()
        );
        services.AddSingleton<InMemoryHouseholdNotices>();
        services.AddSingleton<IHouseholdNotices>(sp =>
            sp.GetRequiredService<InMemoryHouseholdNotices>()
        );
        services.AddSingleton<InMemoryImportRepository>();
        services.AddSingleton<IImportRepository>(sp =>
            sp.GetRequiredService<InMemoryImportRepository>()
        );
        services.AddSingleton<InMemoryArchiveRestoreRepository>();
        services.AddSingleton<IArchiveRestoreRepository>(sp =>
            sp.GetRequiredService<InMemoryArchiveRestoreRepository>()
        );
        services.AddSingleton<InMemoryAccountRepository>();
        services.AddSingleton<IAccountRepository>(sp =>
            sp.GetRequiredService<InMemoryAccountRepository>()
        );
        services.AddSingleton<InMemoryInvitationRepository>();
        services.AddSingleton<IInvitationRepository>(sp =>
            sp.GetRequiredService<InMemoryInvitationRepository>()
        );
    }
}
