namespace KungFood.Domain.Planning;

/// <summary>What is wrong with a recipe on a night, in the order <see cref="NightRules"/> gives them.</summary>
public enum NightFaultKind
{
    Allergy,
    Avoided,
    OverTime,
    RefusedTwice,
}
