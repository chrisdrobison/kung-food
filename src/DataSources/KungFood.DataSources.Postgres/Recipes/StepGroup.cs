namespace KungFood.DataSources.Postgres.Recipes;

public sealed class StepGroup
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid RecipeId { get; set; }

    public int Position { get; set; }

    public string? Name { get; set; }

    public List<Step> Steps { get; set; } = [];
}
