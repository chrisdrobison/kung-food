using KungFood.Domain.Accounts;

namespace KungFood.Domain.Households;

/// <summary>The tenant: the unit everything else belongs to.</summary>
/// <param name="CreatedAt">When it was made; null for a household made before the time was kept.</param>
/// <param name="SuspendedAt">When an instance admin suspended it; null when it is not suspended.</param>
public sealed record Household(
    Guid Id,
    string Name,
    IReadOnlyList<Member> Members,
    DateTimeOffset? CreatedAt = null,
    DateTimeOffset? SuspendedAt = null
)
{
    public bool IsSuspended => SuspendedAt is not null;

    public bool IsOwnedBy(Guid accountId) =>
        Members.Any(m => m.AccountId == accountId && m.Role == HouseholdRole.Owner);

    public bool HasMember(Guid accountId) => Members.Any(m => m.AccountId == accountId);

    public bool HasOtherOwner(Guid accountId) =>
        Members.Any(m => m.AccountId != accountId && m.Role == HouseholdRole.Owner);

    public Household WithOwner(Guid accountId) => WithRole(accountId, HouseholdRole.Owner);

    public Household WithOwnerSteppedDown(Guid accountId) =>
        WithRole(accountId, HouseholdRole.Member);

    public Household WithName(string name) => this with { Name = HouseholdRules.CleanName(name) };

    private Household WithRole(Guid accountId, HouseholdRole role) =>
        this with
        {
            Members =
            [
                .. Members.Select(m => m.AccountId == accountId ? m with { Role = role } : m),
            ],
        };

    /// <summary>The household a new account starts with, which it owns.</summary>
    public static Household CreateStartingHousehold(
        Account owner,
        Guid id,
        DateTimeOffset createdAt
    ) =>
        new(
            id,
            HouseholdRules.BuildStartingName(owner.DisplayName),
            [new Member(owner.Id, owner.DisplayName, HouseholdRole.Owner)],
            createdAt
        );
}
