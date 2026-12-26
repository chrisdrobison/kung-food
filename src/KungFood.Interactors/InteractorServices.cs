using KungFood.Interactors.Models;
using KungFood.Interactors.Storage;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wolverine;

namespace KungFood.Interactors;

public static class InteractorServices
{
    public static void AddKungFoodInteractors(
        this IHostApplicationBuilder builder,
        Action<WolverineOptions>? configure = null
    )
    {
        // A host that registered a clock first, such as a spec with a fake one, keeps it.
        builder.Services.TryAddSingleton(TimeProvider.System);

        builder.Services.TryAddTransient<ModelBudgets>();
        builder.Services.TryAddTransient<StorageQuotas>();
        builder.Services.TryAddTransient<ModelCaller>();
        builder.Services.TryAddTransient<HouseholdFiles>();

        builder.Services.AddWolverine(options =>
        {
            options.EnableRelayOfUserName = false;

            options.Discovery.IncludeAssembly(typeof(InteractorServices).Assembly);

            // The adapter is internal to its data source, so generated code cannot construct it.
            options.CodeGeneration.AlwaysUseServiceLocationFor<IPublicWeb>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IAccountRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IPasswordResetRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IInstanceAdminRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IAdminAccountRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IAdminActionRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IAdminHouseholdRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IAccountDeletionRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IHouseholdDeletionRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IHouseholdDeletionNoticeRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IAdminOverviewRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IModelBudgetRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IModelCeilingRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IHouseholdModelKeyRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IServerSettingsRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<ISignUpInviteRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IEmailSender>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IHouseholdRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IEaterRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IInvitationRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<ICalendarFeedRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IAccessTokenRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IRecipeRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IFoodCatalogue>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IRecipePhotoRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<ICookbookRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IDifferentRecipesRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<ICookbookShareRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IPublicCookbookLinkRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IRecipeCommentRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<ICookbookActivityRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<ICookLogRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IShoppingListRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IPantryRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IHouseholdFoodWeightRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IWeekPlanRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IMenuRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IImportRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IArchiveRestoreRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IPageFetcher>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IVideoReader>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IClientMetadataSource>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IOAuthKeyStore>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IDataProtectionKeyStore>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IOAuthConnectionRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IReadableTextExtractor>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IModelGateway>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IModelUsageRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IStoredBlobRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IStorageCheckRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IStorageQuotaRepository>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<IBlobInventory>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<ModelCaller>();
            options.CodeGeneration.AlwaysUseServiceLocationFor<HouseholdFiles>();

            configure?.Invoke(options);
        });
    }
}
