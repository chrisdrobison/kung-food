using KungFood.Application.Admin;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class AdminMapping
{
    public static AdminOverview ToDetail(this AdminOverviewSummary summary) =>
        new(
            summary.Accounts,
            summary.DisabledAccounts,
            summary.InstanceAdmins,
            summary.Households,
            summary.SuspendedHouseholds,
            summary.SignUpMode.ToContract(),
            summary.OpenSignUpInvites,
            summary.StorageUsedBytes,
            summary.SpendUsd,
            summary.SpendMonthStart,
            summary.ModelCeilingUsd,
            summary.LatestStorageCheck is { } check
                ? new AdminOverviewStorageCheck(
                    check.RanAt,
                    check.UnrecordedCount,
                    check.UnrecordedBytes,
                    check.MissingCount,
                    check.MissingBytes
                )
                : null,
            summary.ModelCeilingUse.ToContract(),
            [.. summary.HouseholdsToCheck.Households.Select(ToContract)],
            summary.HouseholdsToCheck.Total
        );

    public static AdminAccountList ToAccountList(this Domain.Admin.AdminAccountPage page) =>
        new([.. page.Accounts.Select(ToContract)], page.Total, page.Page, page.PageSize);

    public static AdminSettings ToSettings(this ServerSettingsSummary settings) =>
        new(settings.ModelBudgetUsd, settings.StorageQuotaMb, settings.ModelCeilingUsd);

    public static AdminHouseholdList ToHouseholdList(this Domain.Admin.AdminHouseholdPage page) =>
        new([.. page.Households.Select(ToDetail)], page.Total, page.Page, page.PageSize);

    public static AdminHousehold ToDetail(this Domain.Admin.AdminHousehold h) =>
        new(
            h.Id,
            h.Name,
            h.OwnerEmails,
            h.MemberCount,
            h.EaterCount,
            h.RecipeCount,
            h.RecipePhotoCount,
            h.SpentUsd,
            h.BudgetUsd,
            h.HasOwnBudget,
            h.CreatedAt,
            h.Suspended,
            h.Deleting,
            h.StorageUsedBytes,
            h.StorageQuotaBytes,
            h.HasOwnStorageQuota,
            h.BudgetUse.ToContract(),
            h.StorageUse.ToContract(),
            h.DefaultBudgetUsd,
            h.DefaultStorageQuotaBytes
        );

    private static AdminHouseholdToCheck ToContract(this Domain.Admin.HouseholdUse household) =>
        new(
            household.Id,
            household.Name,
            household.Suspended,
            household.SpentUsd,
            household.BudgetUsd,
            household.BudgetUse.ToContract(),
            household.StorageUsedBytes,
            household.StorageQuotaBytes,
            household.StorageUse.ToContract()
        );

    private static LimitUse ToContract(this Domain.Admin.LimitUse use) =>
        use switch
        {
            Domain.Admin.LimitUse.Fine => LimitUse.Fine,
            Domain.Admin.LimitUse.Close => LimitUse.Close,
            Domain.Admin.LimitUse.Reached => LimitUse.Reached,
            _ => throw new ArgumentOutOfRangeException(nameof(use)),
        };

    public static AdminActionList ToActionList(this Domain.Admin.AdminActionPage page) =>
        new([.. page.Entries.Select(ToContract)], page.Total, page.Page, page.PageSize);

    public static SignUpInviteList ToInviteList(
        this IReadOnlyList<Domain.Admin.OpenSignUpInvite> invites,
        bool canEmail
    ) =>
        new(
            [
                .. invites.Select(i => new SignUpInviteSummary(
                    i.Id,
                    i.Email,
                    i.MadeBy,
                    i.CreatedAt,
                    i.ExpiresAt
                )),
            ],
            canEmail
        );

    public static CreatedSignUpInvite ToContract(this CreateSignUpInviteResult made) =>
        new(made.Id, made.Token, made.ExpiresAt, made.Emailed);

    public static SignUpMode ToContract(this Domain.Admin.SignUpMode mode) =>
        mode switch
        {
            Domain.Admin.SignUpMode.Open => SignUpMode.Open,
            Domain.Admin.SignUpMode.InviteOnly => SignUpMode.InviteOnly,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };

    public static Domain.Admin.SignUpMode ToDomain(this SignUpMode mode) =>
        mode switch
        {
            SignUpMode.Open => Domain.Admin.SignUpMode.Open,
            SignUpMode.InviteOnly => Domain.Admin.SignUpMode.InviteOnly,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };

    private static Contracts.AdminActionEntry ToContract(
        this Domain.Admin.AdminActionEntry entry
    ) =>
        new(
            entry.Id,
            entry.AdminAccountId,
            entry.AdminEmail,
            entry.AdminName,
            entry.Action switch
            {
                Domain.Admin.AdminActionKind.AdminGranted => AdminActionKind.AdminGranted,
                Domain.Admin.AdminActionKind.AdminRevoked => AdminActionKind.AdminRevoked,
                Domain.Admin.AdminActionKind.AccountDisabled => AdminActionKind.AccountDisabled,
                Domain.Admin.AdminActionKind.AccountEnabled => AdminActionKind.AccountEnabled,
                Domain.Admin.AdminActionKind.SignUpsClosed => AdminActionKind.SignUpsClosed,
                Domain.Admin.AdminActionKind.SignUpsOpened => AdminActionKind.SignUpsOpened,
                Domain.Admin.AdminActionKind.SignUpInviteMade => AdminActionKind.SignUpInviteMade,
                Domain.Admin.AdminActionKind.SignUpInviteRevoked =>
                    AdminActionKind.SignUpInviteRevoked,
                Domain.Admin.AdminActionKind.ModelBudgetDefaultSet =>
                    AdminActionKind.ModelBudgetDefaultSet,
                Domain.Admin.AdminActionKind.HouseholdBudgetSet =>
                    AdminActionKind.HouseholdBudgetSet,
                Domain.Admin.AdminActionKind.HouseholdBudgetCleared =>
                    AdminActionKind.HouseholdBudgetCleared,
                Domain.Admin.AdminActionKind.ModelCeilingSet => AdminActionKind.ModelCeilingSet,
                Domain.Admin.AdminActionKind.ModelCeilingCleared =>
                    AdminActionKind.ModelCeilingCleared,
                Domain.Admin.AdminActionKind.HouseholdSuspended =>
                    AdminActionKind.HouseholdSuspended,
                Domain.Admin.AdminActionKind.HouseholdResumed => AdminActionKind.HouseholdResumed,
                Domain.Admin.AdminActionKind.StorageQuotaDefaultSet =>
                    AdminActionKind.StorageQuotaDefaultSet,
                Domain.Admin.AdminActionKind.HouseholdStorageQuotaSet =>
                    AdminActionKind.HouseholdStorageQuotaSet,
                Domain.Admin.AdminActionKind.HouseholdStorageQuotaCleared =>
                    AdminActionKind.HouseholdStorageQuotaCleared,
                Domain.Admin.AdminActionKind.HouseholdDeleted => AdminActionKind.HouseholdDeleted,
                Domain.Admin.AdminActionKind.AccountDeleted => AdminActionKind.AccountDeleted,
                _ => throw new ArgumentOutOfRangeException(nameof(entry)),
            },
            entry.TargetKind switch
            {
                Domain.Admin.AdminTargetKind.Account => AdminTargetKind.Account,
                Domain.Admin.AdminTargetKind.Server => AdminTargetKind.Server,
                Domain.Admin.AdminTargetKind.SignUpInvite => AdminTargetKind.SignUpInvite,
                Domain.Admin.AdminTargetKind.Household => AdminTargetKind.Household,
                _ => throw new ArgumentOutOfRangeException(nameof(entry)),
            },
            entry.TargetId,
            entry.TargetName,
            entry.Details,
            entry.At
        );

    private static Contracts.AdminAccount ToContract(this Domain.Admin.AdminAccount account) =>
        new(
            account.Id,
            account.Email,
            account.DisplayName,
            account.CreatedAt,
            account.LastSignInAt,
            [.. account.SignInMethods.Select(ToContract)],
            [
                .. account.Households.Select(h => new AdminAccountHousehold(
                    h.Id,
                    h.Name,
                    h.Role.ToContract()
                )),
            ],
            account.IsInstanceAdmin,
            account.IsDisabled
        );

    private static AdminSignInMethod ToContract(this Domain.Admin.SignInMethod method) =>
        method switch
        {
            Domain.Admin.SignInMethod.Passkey => AdminSignInMethod.Passkey,
            Domain.Admin.SignInMethod.Password => AdminSignInMethod.Password,
            Domain.Admin.SignInMethod.Google => AdminSignInMethod.Google,
            _ => throw new ArgumentOutOfRangeException(nameof(method)),
        };

    private static HouseholdRole ToContract(this Domain.Households.HouseholdRole role) =>
        role switch
        {
            Domain.Households.HouseholdRole.Owner => HouseholdRole.Owner,
            Domain.Households.HouseholdRole.Member => HouseholdRole.Member,
            _ => throw new ArgumentOutOfRangeException(nameof(role)),
        };
}
