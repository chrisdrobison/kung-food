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

    private static HouseholdRole ToContract(this Domain.Households.HouseholdRole role) =>
        role switch
        {
            Domain.Households.HouseholdRole.Owner => HouseholdRole.Owner,
            Domain.Households.HouseholdRole.Member => HouseholdRole.Member,
            _ => throw new ArgumentOutOfRangeException(nameof(role)),
        };
}
