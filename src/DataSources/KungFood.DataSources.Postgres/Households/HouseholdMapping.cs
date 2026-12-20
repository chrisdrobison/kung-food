namespace KungFood.DataSources.Postgres.Households;

internal static class HouseholdMapping
{
    public static Domain.Households.Household ToDomain(this Household row) =>
        new(
            row.Id,
            row.Name,
            [
                .. row
                    .Members.OrderBy(m => m.Role)
                    .ThenBy(m => m.Account.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(m => m.AccountId)
                    .Select(m => new Domain.Households.Member(
                        m.AccountId,
                        m.Account.DisplayName,
                        m.Role
                    )),
            ],
            row.CreatedAt,
            row.SuspendedAt
        );

    public static Household ToRow(this Domain.Households.Household household) =>
        new()
        {
            Id = household.Id,
            Name = household.Name,
            CreatedAt = household.CreatedAt?.ToUniversalTime(),
            SuspendedAt = household.SuspendedAt?.ToUniversalTime(),
            Members =
            [
                .. household.Members.Select(m => new Member
                {
                    HouseholdId = household.Id,
                    AccountId = m.AccountId,
                    Role = m.Role,
                    JoinedAt = household.CreatedAt?.ToUniversalTime(),
                }),
            ],
        };
}
