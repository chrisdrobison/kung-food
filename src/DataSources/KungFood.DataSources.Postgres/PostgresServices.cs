using KungFood.DataSources.Postgres.AccessTokens;
using KungFood.DataSources.Postgres.Accounts;
using KungFood.DataSources.Postgres.Admin;
using KungFood.DataSources.Postgres.ArchiveRestores;
using KungFood.DataSources.Postgres.Calendar;
using KungFood.DataSources.Postgres.CookbookActivity;
using KungFood.DataSources.Postgres.Cookbooks;
using KungFood.DataSources.Postgres.CookbookSharing;
using KungFood.DataSources.Postgres.CookLog;
using KungFood.DataSources.Postgres.DataProtection;
using KungFood.DataSources.Postgres.Eaters;
using KungFood.DataSources.Postgres.Foods;
using KungFood.DataSources.Postgres.Households;
using KungFood.DataSources.Postgres.Imports;
using KungFood.DataSources.Postgres.Invitations;
using KungFood.DataSources.Postgres.Menus;
using KungFood.DataSources.Postgres.Models;
using KungFood.DataSources.Postgres.OAuth;
using KungFood.DataSources.Postgres.Pantry;
using KungFood.DataSources.Postgres.Planning;
using KungFood.DataSources.Postgres.PublicCookbooks;
using KungFood.DataSources.Postgres.RecipeComments;
using KungFood.DataSources.Postgres.RecipePhotos;
using KungFood.DataSources.Postgres.Recipes;
using KungFood.DataSources.Postgres.Shopping;
using KungFood.DataSources.Postgres.Storage;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Wolverine.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres;

public static class PostgresServices
{
    public const string DatabaseName = "kungfood";

    public static void AddKungFoodPostgres(this IHostApplicationBuilder builder)
    {
        builder.AddNpgsqlDataSource(DatabaseName);
        builder.Services.AddDbContextWithWolverineIntegration<KungFoodDbContext>(
            (services, options) =>
                options.UseNpgsql(services.GetRequiredService<NpgsqlDataSource>())
        );

        builder
            .Services.AddOpenIddict()
            .AddCore(core =>
                core.UseEntityFrameworkCore()
                    .UseDbContext<KungFoodDbContext>()
                    .ReplaceDefaultEntities<OAuthClient, OAuthGrant, OAuthScope, OAuthToken, Guid>()
            );

        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddScoped<IOAuthKeyStore, OAuthKeyStore>();
        builder.Services.AddScoped<IDataProtectionKeyStore, DataProtectionKeyStore>();
        builder.Services.AddScoped<IOAuthConnectionRepository, OAuthConnectionRepository>();
        builder.Services.AddScoped<IAccountRepository, AccountRepository>();
        builder.Services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        builder.Services.AddScoped<IInstanceAdminRepository, InstanceAdminRepository>();
        builder.Services.AddScoped<IAdminAccountRepository, AdminAccountRepository>();
        builder.Services.AddScoped<IAdminHouseholdRepository, AdminHouseholdRepository>();
        builder.Services.AddScoped<IAccountDeletionRepository, AccountDeletionRepository>();
        builder.Services.AddScoped<IAdminOverviewRepository, AdminOverviewRepository>();
        builder.Services.AddScoped<IModelBudgetRepository, ModelBudgetRepository>();
        builder.Services.AddScoped<IModelCeilingRepository, ModelCeilingRepository>();
        builder.Services.AddScoped<IStorageQuotaRepository, StorageQuotaRepository>();
        builder.Services.AddScoped<IAdminActionRepository, AdminActionRepository>();
        builder.Services.AddScoped<IServerSettingsRepository, ServerSettingsRepository>();
        builder.Services.AddScoped<ISignUpInviteRepository, SignUpInviteRepository>();
        builder.Services.AddScoped<IHouseholdRepository, HouseholdRepository>();
        builder.Services.AddScoped<IHouseholdDeletionRepository, HouseholdDeletionRepository>();
        builder.Services.AddScoped<
            IHouseholdDeletionNoticeRepository,
            HouseholdDeletionNoticeRepository
        >();
        builder.Services.AddScoped<IEaterRepository, EaterRepository>();
        builder.Services.AddScoped<IInvitationRepository, InvitationRepository>();
        builder.Services.AddScoped<IRecipeRepository, RecipeRepository>();
        builder.Services.AddScoped<IRecipePhotoRepository, RecipePhotoRepository>();
        builder.Services.AddScoped<ICookbookRepository, CookbookRepository>();
        builder.Services.AddScoped<IDifferentRecipesRepository, DifferentRecipesRepository>();
        builder.Services.AddScoped<ICookbookShareRepository, CookbookShareRepository>();
        builder.Services.AddScoped<IPublicCookbookLinkRepository, PublicCookbookLinkRepository>();
        builder.Services.AddScoped<IRecipeCommentRepository, RecipeCommentRepository>();
        builder.Services.AddScoped<ICookbookActivityRepository, CookbookActivityRepository>();
        builder.Services.AddScoped<ICookLogRepository, CookLogRepository>();
        builder.Services.AddScoped<IShoppingListRepository, ShoppingListRepository>();
        builder.Services.AddScoped<IPantryRepository, PantryRepository>();
        builder.Services.AddScoped<IHouseholdFoodWeightRepository, HouseholdFoodWeightRepository>();
        builder.Services.AddScoped<IWeekPlanRepository, WeekPlanRepository>();
        builder.Services.AddScoped<IMenuRepository, MenuRepository>();
        builder.Services.AddScoped<ICalendarFeedRepository, CalendarFeedRepository>();
        builder.Services.AddScoped<IAccessTokenRepository, AccessTokenRepository>();
        builder.Services.AddScoped<IImportRepository, ImportRepository>();
        builder.Services.AddScoped<IArchiveRestoreRepository, ArchiveRestoreRepository>();
        builder.Services.AddScoped<IModelUsageRepository, ModelUsageRepository>();
        builder.Services.AddScoped<IStoredBlobRepository, StoredBlobRepository>();
        builder.Services.AddScoped<IStorageCheckRepository, StorageCheckRepository>();
        builder.Services.AddSingleton<IFoodCatalogue, PostgresFoodCatalogue>();
    }

    /// <summary>Registers the keeping of households' model keys, sealed with the given 32-byte key. Only a host that has the secret calls it.</summary>
    public static void AddKungFoodHouseholdModelKeys(
        this IHostApplicationBuilder builder,
        byte[] sealingKey
    )
    {
        builder.Services.AddSingleton(new ModelKeySealer(sealingKey));
        builder.Services.AddScoped<IHouseholdModelKeyRepository, HouseholdModelKeyRepository>();
    }
}
