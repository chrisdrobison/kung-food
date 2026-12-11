namespace KungFood.Domain.Planning;

/// <summary>The proposal for one day: a pick and up to two alternates, none when no recipe is left.</summary>
public sealed record ProposedDay(
    DateOnly Day,
    ProposedRecipe? Pick,
    IReadOnlyList<ProposedRecipe> Alternates
);
