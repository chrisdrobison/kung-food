using KungFood.Domain.Accounts;

namespace KungFood.Domain.Households;

/// <summary>The tenant: the unit everything else belongs to.</summary>
public sealed record Household(Guid Id, string Name, IReadOnlyList<Member> Members)
{
    public bool IsOwnedBy(Guid accountId) =>
        Members.Any(m => m.AccountId == accountId && m.Role == HouseholdRole.Owner);

    public Household Renamed(string name) => this with { Name = HouseholdRules.CleanName(name) };

    /// <summary>The household a new account starts with, which it owns.</summary>
    public static Household StartedBy(Account owner, Guid id) =>
        new(
            id,
            HouseholdRules.StartingName(owner.DisplayName),
            [new Member(owner.Id, owner.DisplayName, HouseholdRole.Owner)]
        );
}
