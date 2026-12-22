using KungFood.Domain.Households;

namespace KungFood.Domain.Eaters;

public static class EaterRules
{
    public const int NameMaxLength = 100;

    public static string CleanName(string? name) => (name ?? "").Trim();

    public static IReadOnlyList<DietaryFlag> CleanFlags(IEnumerable<DietaryFlag>? flags) =>
        [.. (flags ?? []).Distinct().Order()];

    /// <summary>Everyone who eats in the household: its members, owners first, then the eaters with no login by name.</summary>
    public static IReadOnlyList<Eater> BuildRoster(
        Household household,
        IReadOnlyList<Eater> kept
    ) =>
        [
            .. household.Members.Select(member =>
                Eater.FromMember(member, kept.FirstOrDefault(e => e.Id == member.AccountId))
            ),
            .. kept.Where(e => !e.IsMember)
                .OrderBy(e => e.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(e => e.Id),
        ];
}
