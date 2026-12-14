namespace KungFood.Domain.Households;

public static class HouseholdRules
{
    public const int NameMaxLength = 100;

    public static string CleanName(string? name) => (name ?? "").Trim();

    /// <summary>What is wrong with a cleaned name, or null when it can be kept.</summary>
    public static HouseholdNameProblem? NameProblem(string cleanName) =>
        cleanName.Length switch
        {
            0 => HouseholdNameProblem.Missing,
            > NameMaxLength => HouseholdNameProblem.TooLong,
            _ => null,
        };
}
