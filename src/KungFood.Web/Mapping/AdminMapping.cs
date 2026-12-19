using KungFood.Application.Admin;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class AdminMapping
{
    public static AdminOverview ToDetail(this AdminOverviewSummary summary) =>
        new(summary.InstanceAdmins);

    public static AdminAccountList ToList(this Domain.Admin.AdminAccountPage page) =>
        new([.. page.Accounts.Select(ToContract)], page.Total, page.Page, page.PageSize);

    public static AdminActionList ToList(this Domain.Admin.AdminActionPage page) =>
        new([.. page.Entries.Select(ToContract)], page.Total, page.Page, page.PageSize);

    private static Contracts.AdminActionEntry ToContract(
        this Domain.Admin.AdminActionEntry entry
    ) =>
        new(
            entry.Id,
            entry.AdminAccountId,
            entry.AdminEmail,
            entry.Action switch
            {
                Domain.Admin.AdminActionKind.AdminGranted => AdminActionKind.AdminGranted,
                Domain.Admin.AdminActionKind.AdminRevoked => AdminActionKind.AdminRevoked,
                Domain.Admin.AdminActionKind.AccountDisabled => AdminActionKind.AccountDisabled,
                Domain.Admin.AdminActionKind.AccountEnabled => AdminActionKind.AccountEnabled,
                _ => throw new ArgumentOutOfRangeException(nameof(entry)),
            },
            entry.TargetKind switch
            {
                Domain.Admin.AdminTargetKind.Account => AdminTargetKind.Account,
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
