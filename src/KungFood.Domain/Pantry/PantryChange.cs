namespace KungFood.Domain.Pantry;

/// <summary>What a rule did to a pantry: the new pantry to keep, a refusal, or nothing to keep because nothing would change.</summary>
public sealed record PantryChange(HouseholdPantry? Changed, PantryProblem? Problem)
{
    public static PantryChange Unchanged { get; } = new(null, null);

    public static PantryChange Kept(HouseholdPantry pantry) => new(pantry, null);

    public static PantryChange Refused(PantryProblem problem) => new(null, problem);
}
