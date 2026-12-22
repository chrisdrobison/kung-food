namespace KungFood.Domain.Households;

public static class HouseholdRules
{
    public const int NameMaxLength = 100;

    private const string StartingSuffix = "'s household";

    /// <summary>The name a new account's household starts with: the owner's name, cut so the whole fits <see cref="NameMaxLength"/>.</summary>
    public static string BuildStartingName(string ownerDisplayName)
    {
        var room = NameMaxLength - StartingSuffix.Length;
        var owner = ownerDisplayName;
        if (owner.Length > room)
        {
            owner = owner[..room];
            if (char.IsHighSurrogate(owner[^1]))
                owner = owner[..^1];
        }
        return owner + StartingSuffix;
    }

    public static string CleanName(string? name) => (name ?? "").Trim();

    /// <summary>What is wrong with a cleaned name, or null when it can be kept.</summary>
    public static HouseholdNameProblem? FindNameProblem(string cleanName) =>
        cleanName.Length switch
        {
            0 => HouseholdNameProblem.Missing,
            > NameMaxLength => HouseholdNameProblem.TooLong,
            _ => null,
        };
}
