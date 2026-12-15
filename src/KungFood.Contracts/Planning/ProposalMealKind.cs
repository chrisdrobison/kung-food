namespace KungFood.Contracts;

/// <summary>A kind of meal: give exactly one of the three.</summary>
/// <param name="Tag">A recipe tag of the household, in any case.</param>
/// <param name="Group">A protein group among the recipe's recognised ingredient lines.</param>
/// <param name="Meatless">True for a recipe whose recognised lines have no meat, poultry or seafood.</param>
public sealed record ProposalMealKind(
    string? Tag = null,
    ProteinGroup? Group = null,
    bool? Meatless = null
);
