namespace KungFood.DataSources.Postgres.Recipes;

public sealed class StepIngredientLink
{
    public Guid HouseholdId { get; set; }

    public Guid StepId { get; set; }

    public int Start { get; set; }

    public int Length { get; set; }

    public Guid LineId { get; set; }
}
