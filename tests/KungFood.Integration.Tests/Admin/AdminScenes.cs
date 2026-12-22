using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Admin;

internal static class AdminScenes
{
    public static async Task RemoveAllAdminsAsync(this UseCaseSystem app)
    {
        await using var admin = await Databases.Open(app.System, Databases.AdminResource);
        await Databases.Run(admin, """DELETE FROM "InstanceAdmins" """);
    }

    public static async Task MakeAdminAsync(this UseCaseSystem app, Guid accountId)
    {
        await using var admin = await Databases.Open(app.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            """INSERT INTO "InstanceAdmins" ("AccountId", "GrantedAt") VALUES (@id, now())""",
            ("id", accountId)
        );
    }

    public static async Task ClearSavedModelBudgetAsync(this UseCaseSystem app)
    {
        await using var admin = await Databases.Open(app.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            """UPDATE "ServerSettings" SET "MonthlyModelBudgetUsd" = NULL"""
        );
    }

    public static async Task ClearSavedModelCeilingAsync(this UseCaseSystem app)
    {
        await using var admin = await Databases.Open(app.System, Databases.AdminResource);
        await Databases.Run(admin, """UPDATE "ServerSettings" SET "ModelCeilingUsd" = NULL""");
    }

    public static async Task ClearSavedStorageQuotaAsync(this UseCaseSystem app)
    {
        await using var admin = await Databases.Open(app.System, Databases.AdminResource);
        await Databases.Run(
            admin,
            """UPDATE "ServerSettings" SET "HouseholdStorageQuotaMb" = NULL"""
        );
    }
}
