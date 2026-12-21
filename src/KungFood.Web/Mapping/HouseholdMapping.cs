using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class HouseholdMapping
{
    public static HouseholdSummary ToSummary(
        this Domain.Households.Household household,
        Guid accountId
    ) =>
        new(
            household.Id,
            household.Name,
            household.Members.Single(m => m.AccountId == accountId).Role.ToContract(),
            [
                .. household.Members.Select(m => new HouseholdMember(
                    m.AccountId,
                    m.DisplayName,
                    m.Role.ToContract()
                )),
            ],
            household.IsSuspended
        );

    public static HouseholdDeletionPreview ToContract(
        this Domain.Households.HouseholdDeletionPreview preview
    ) => new(preview.Name, preview.Members, preview.Recipes, preview.Photos, preview.Bytes);

    public static HouseholdDeletionNotice ToContract(
        this Domain.Households.HouseholdDeletionNotice notice
    ) => new(notice.Id, notice.HouseholdName, notice.DeletedBy, notice.DeletedAt);

    private static HouseholdRole ToContract(this Domain.Households.HouseholdRole role) =>
        role switch
        {
            Domain.Households.HouseholdRole.Owner => HouseholdRole.Owner,
            Domain.Households.HouseholdRole.Member => HouseholdRole.Member,
            _ => throw new ArgumentOutOfRangeException(nameof(role)),
        };
}
